using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Exposes a caller-owned scalar inside a live data tree.</summary>
public sealed class RmlDataTreeLeaf : RmlDataTreeNode
{
    private readonly Func<object?> _get;

    /// <summary>Creates a live leaf with an optional setter.</summary>
    /// <param name="get">Returns a supported variant, including null for an empty variant.</param>
    /// <param name="trySet">Receives an owned variant. Return false to decline the assignment without changing the source.</param>
    /// <remarks>Callbacks run on the session thread and must avoid RmlUi re-entry. Omit the setter for read-only access.</remarks>
    public RmlDataTreeLeaf(Func<object?> get, Func<object?, bool>? trySet = null)
    {
        ArgumentNullException.ThrowIfNull(get);
        _get = get;
        TrySet = trySet;
    }

    internal Func<object?, bool>? TrySet { get; }

    internal object? Read()
    {
        var value = _get();
        return value is string text ? RmlUi.Utf8Text(text) : value;
    }
}

public sealed partial class RmlDataModel
{
    private readonly Dictionary<string, List<long>> _liveDataTreeSlots = new(StringComparer.Ordinal);

    /// <summary>Binds a read-only snapshot of a nested map or list to an RML variable.</summary>
    /// <param name="name">Name of the RML variable.</param>
    /// <param name="root">A dictionary of string keys and object values, or a read-only list of object values.</param>
    /// <returns>This model.</returns>
    /// <remarks>Nested dictionaries and lists use the same shapes as the root. Scalar leaves use the values supported by
    /// <see cref="BindVariantFunc"/>, including null for an empty variant. Map keys start with an ASCII letter and contain
    /// only ASCII letters, digits and underscores. The model copies the input and accepts up to 64 levels and 65,536 nodes,
    /// counting the root.</remarks>
    public RmlDataModel BindDataTree(string name, object root) => PublishDataTree(name, root, replace: false);

    /// <summary>Binds a snapshot whose existing scalar leaves can be written by C# and RML.</summary>
    /// <param name="name">Name of the RML variable.</param>
    /// <param name="root">A dictionary of string keys and object values, or a read-only list of object values.</param>
    /// <returns>This model.</returns>
    /// <remarks>The input follows the constraints of <see cref="BindDataTree"/>. A successful write can change the
    /// leaf's variant type and marks the root dirty. Use <see cref="ReplaceDataTree"/> to change keys or list lengths.
    /// Writes affect the model's copy of the input.</remarks>
    public RmlDataModel BindWritableDataTree(string name, object root) => PublishDataTree(name, root, replace: false, writable: true);

    /// <summary>Binds a nested map or list containing live scalar leaves.</summary>
    /// <param name="name">Name of the RML variable.</param>
    /// <param name="root">A dictionary of string keys and object values, or a read-only list of object values.</param>
    /// <returns>This model.</returns>
    /// <remarks>The input follows the constraints of <see cref="BindDataTree"/>. A <see cref="RmlDataTreeLeaf"/>
    /// reads from and optionally writes to its source. Ordinary leaves are copied and read-only.
    /// After changing an external value, call <see cref="DirtyVariable"/> to refresh RML views.
    /// Use <see cref="ReplaceDataTree"/> to update keys, lengths or leaf descriptors.</remarks>
    public RmlDataModel BindLiveDataTree(string name, object root) => PublishDataTree(name, root, replace: false, live: true);

    /// <summary>Replaces a bound data tree and marks the root dirty.</summary>
    /// <param name="name">Name of the bound RML variable.</param>
    /// <param name="root">The complete replacement snapshot. Its root must have the same kind as the bound tree.</param>
    /// <returns>This model.</returns>
    /// <remarks>Existing addresses resolve the replacement on their next operation, and the bound tree keeps its write
    /// policy. A rejected snapshot preserves the previous tree and its dirty state.</remarks>
    public RmlDataModel ReplaceDataTree(string name, object root) => PublishDataTree(name, root, replace: true);

    private RmlDataModel PublishDataTree(string name, object root, bool replace, bool writable = false, bool live = false)
    {
        Guard();
        name = RmlUi.Utf8Text(RmlUi.Name(name), nameof(name));
        live |= replace && _liveDataTreeSlots.ContainsKey(name);
        var snapshot = DataSnapshot.Create(root, live);
        Guard();
        if (live)
        {
            PublishLiveDataTree(name, snapshot, replace);
            return this;
        }
        using var transfer = new GCHandle<List<DataSnapshot.Node>>(snapshot);
        var source = (nuint)GCHandle<List<DataSnapshot.Node>>.ToIntPtr(transfer);
        _context.Ui.Check(writable
            ? Native.ModelBindWritableDataTree(_id, name, source, Callbacks.ReadDataSnapshotCallback)
            : Native.ModelPublishDataTree(_id, name, source, Callbacks.ReadDataSnapshotCallback, replace));
        return this;
    }

    private void PublishLiveDataTree(string name, List<DataSnapshot.Node> snapshot, bool replace)
    {
        var ui = _context.Ui;
        var tokens = new List<long>();
        var previous = replace ? _liveDataTreeSlots[name] : null;
        if (!replace && !_liveDataTreeSlots.TryAdd(name, tokens))
            throw new RmlException($"Data variable is already bound: {name}");

        long result;
        bool published = false;
        try
        {
            for (int i = 0; i < snapshot.Count; i++)
            {
                var node = snapshot[i];
                if (node.Value is not RmlDataTreeLeaf leaf) continue;
                long token = ui.NextFunctionToken();
                tokens.Add(token);
                ui.ScalarSlots.Add(token, new(leaf.Read, leaf.TrySet));
                snapshot[i] = node with { Slot = token };
            }

            using var transfer = new GCHandle<List<DataSnapshot.Node>>(snapshot);
            var source = (nuint)GCHandle<List<DataSnapshot.Node>>.ToIntPtr(transfer);
            result = Native.ModelPublishLiveDataTree(_id, name, source, Callbacks.ReadLiveDataSnapshotCallback,
                Callbacks.ReadScalarCallback, Callbacks.WriteScalarCallback, replace);
            published = result >= 0;
            // Native has either committed or rolled back before Check can surface a deferred callback error.
            if (published && previous is not null)
            {
                _liveDataTreeSlots[name] = tokens;
                ReleaseLiveDataTreeSlots(previous);
            }
        }
        finally
        {
            if (!published)
            {
                if (!replace) _liveDataTreeSlots.Remove(name);
                ReleaseLiveDataTreeSlots(tokens);
            }
        }
        ui.Check(result);
    }

    private void ReleaseLiveDataTreeSlots(List<long> tokens)
    {
        foreach (long token in tokens) _context.Ui.ScalarSlots.Remove(token);
    }

    private void DetachLiveDataTreeSlots()
    {
        foreach (var tokens in _liveDataTreeSlots.Values) ReleaseLiveDataTreeSlots(tokens);
        _liveDataTreeSlots.Clear();
    }
}

internal static class DataSnapshot
{
    private const int MaxDepth = 64;
    private const int MaxNodes = 65_536;

    internal readonly record struct Node(int Parent, RmlDataVariableKind Kind, string? Name, object? Value = null, long Slot = 0);

    internal static List<Node> Create(object root, bool live)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (root is not IReadOnlyDictionary<string, object?> and not IReadOnlyList<object?>)
            throw new ArgumentException("The data tree root must be a dictionary or list.", nameof(root));

        var snapshot = new List<Node>();
        var ancestors = new HashSet<object>(ReferenceEqualityComparer.Instance);
        Copy(root, parent: -1, name: null, depth: 1);
        return snapshot;

        void Copy(object? value, int parent, string? name, int depth)
        {
            if (depth > MaxDepth) throw new ArgumentException($"A data tree can contain at most {MaxDepth} levels.", nameof(root));
            if (snapshot.Count >= MaxNodes)
                throw new ArgumentException($"A data tree can contain at most {MaxNodes} nodes.", nameof(root));
            int index = snapshot.Count;
            switch (value)
            {
                case IReadOnlyDictionary<string, object?> map:
                    Enter(map);
                    snapshot.Add(new(parent, RmlDataVariableKind.Struct, name));
                    var names = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var (member, child) in map)
                    {
                        if (!IsMemberName(member) || !names.Add(member))
                            throw new ArgumentException("A data tree contains an invalid or duplicate member name.", nameof(root));
                        Copy(child, index, member, depth + 1);
                    }
                    ancestors.Remove(map);
                    break;
                case IReadOnlyList<object?> list:
                    Enter(list);
                    snapshot.Add(new(parent, RmlDataVariableKind.Array, name));
                    foreach (var child in list)
                        Copy(child, index, null, depth + 1);
                    ancestors.Remove(list);
                    break;
                case RmlDataTreeLeaf when !live:
                    throw new ArgumentException("Live leaves require a live data tree.", nameof(root));
                default:
                    snapshot.Add(new(parent, RmlDataVariableKind.Scalar, name, value is string text ? RmlUi.Utf8Text(text) : value));
                    break;
            }
        }

        void Enter(object container)
        {
            if (!ancestors.Add(container)) throw new ArgumentException("A data tree cannot contain a cycle.", nameof(root));
        }
    }

    internal static bool IsMemberName(string? name)
    {
        if (string.IsNullOrEmpty(name) || !char.IsAsciiLetter(name[0])) return false;
        foreach (char character in name.AsSpan(1))
            if (!char.IsAsciiLetterOrDigit(character) && character != '_') return false;
        return true;
    }
}
