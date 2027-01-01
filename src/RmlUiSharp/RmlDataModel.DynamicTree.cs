using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Describes a live scalar or container in a dynamic data tree.</summary>
public abstract class RmlDataTreeNode
{
    private protected RmlDataTreeNode() { }
}

/// <summary>Exposes a live array with caller-defined length and indexed children.</summary>
public sealed class RmlDataTreeArray : RmlDataTreeNode
{
    /// <summary>Creates an array whose length and zero-based children are resolved on demand.</summary>
    /// <param name="getCount">Returns a nonnegative length.</param>
    /// <param name="getChild">Returns the current node at an index, or null when absent.</param>
    public RmlDataTreeArray(Func<int> getCount, Func<int, RmlDataTreeNode?> getChild)
    {
        ArgumentNullException.ThrowIfNull(getCount);
        ArgumentNullException.ThrowIfNull(getChild);
        GetCount = getCount;
        GetChild = getChild;
    }

    internal Func<int> GetCount { get; }
    internal Func<int, RmlDataTreeNode?> GetChild { get; }

    internal int Count()
    {
        var count = GetCount();
        return count >= 0 ? count : throw new InvalidOperationException("A dynamic data tree array returned a negative length.");
    }
}

/// <summary>Exposes a live structure with caller-defined members.</summary>
public sealed class RmlDataTreeObject : RmlDataTreeNode
{
    /// <summary>Creates a structure whose member names and children are resolved on demand.</summary>
    /// <param name="getNames">Returns the current names for definition reflection.</param>
    /// <param name="getChild">Returns the current node for a name, or null when absent.</param>
    /// <remarks>Each name must be unique, starting with an ASCII letter followed by ASCII letters, digits or underscores.</remarks>
    public RmlDataTreeObject(Func<IReadOnlyList<string>> getNames, Func<string, RmlDataTreeNode?> getChild)
    {
        ArgumentNullException.ThrowIfNull(getNames);
        ArgumentNullException.ThrowIfNull(getChild);
        GetNames = getNames;
        GetChild = getChild;
    }

    internal Func<IReadOnlyList<string>> GetNames { get; }
    internal Func<string, RmlDataTreeNode?> GetChild { get; }
}

public sealed partial class RmlDataModel
{
    private readonly List<long> _dynamicDataTreeTokens = [];

    /// <summary>Binds a caller-owned array or structure whose shape is resolved as RmlUi accesses it.</summary>
    /// <param name="name">Variable name used by RML.</param>
    /// <param name="root">A <see cref="RmlDataTreeArray"/> or <see cref="RmlDataTreeObject"/>.</param>
    /// <returns>This model.</returns>
    /// <remarks>Callbacks run on this session's thread. Keep lookup callbacks free of side effects and calls into RmlUi.
    /// Call <see cref="DirtyVariable"/> after changing the source so existing views refresh. Lookups support up to
    /// 64 child levels below the root and 65,536 distinct address and kind pairs over the lifetime of a binding.</remarks>
    public RmlDataModel BindDynamicDataTree(string name, RmlDataTreeNode root)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(root);
        name = RmlUi.Utf8Text(RmlUi.Name(name), nameof(name));
        var kind = root switch
        {
            RmlDataTreeArray => RmlDataVariableKind.Array,
            RmlDataTreeObject => RmlDataVariableKind.Struct,
            _ => throw new ArgumentException("The dynamic data tree root must be an array or structure.", nameof(root))
        };
        var ui = _context.Ui;
        var token = ui.NextFunctionToken();
        _dynamicDataTreeTokens.EnsureCapacity(_dynamicDataTreeTokens.Count + 1);
        ui.DynamicDataTrees.Add(token, root);
        var bound = false;
        try
        {
            var result = Native.ModelBindDynamicDataTree(_id, name, kind, token, Callbacks.AccessDynamicDataTreeCallback);
            bound = result >= 0;
            if (bound) _dynamicDataTreeTokens.Add(token);
            ui.Check(result);
        }
        finally
        {
            if (!bound) ui.DynamicDataTrees.Remove(token);
        }
        return this;
    }

    private void DetachDynamicDataTreeSlots()
    {
        foreach (var token in _dynamicDataTreeTokens) _context.Ui.DynamicDataTrees.Remove(token);
        _dynamicDataTreeTokens.Clear();
    }
}

public sealed partial class RmlUi
{
    internal Dictionary<long, RmlDataTreeNode> DynamicDataTrees { get; } = [];
}
