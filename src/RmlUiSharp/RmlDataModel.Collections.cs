using System.Collections.Specialized;

namespace RmlUiSharp;

public sealed partial class RmlDataModel
{
    /// <summary>Binds a collection to an RML array for indexed expressions and <c>data-for</c>.</summary>
    /// <typeparam name="T">A string, Boolean, integer, single or double.</typeparam>
    /// <param name="name">Name of the RML variable.</param>
    /// <param name="items">Collection retained for the lifetime of the binding.</param>
    /// <returns>This model.</returns>
    /// <remarks>Changes from <see cref="INotifyCollectionChanged"/> are delivered on the next update.
    /// For plain lists and arrays call <see cref="DirtyVariable"/> after changing the contents.
    /// A mutable list also accepts assignments to individual items from RML.</remarks>
    public RmlDataModel Bind<T>(string name, IReadOnlyList<T> items)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(items);
        var property = RmlProperty.FromList(RmlUi.Name(name), "", () => items);
        AttachProperty(property);
        return this;
    }

    /// <summary>Binds a root array of scalar lists for indexed expressions and nested <c>data-for</c>.</summary>
    /// <typeparam name="T">A string, Boolean, integer, single or double.</typeparam>
    /// <param name="name">Name of the RML variable.</param>
    /// <param name="lists">The outer list. Null inner lists appear empty.</param>
    /// <returns>This model.</returns>
    /// <remarks>Each inner list has its own size. Writable inner lists accept assignments to scalar entries.
    /// Observable membership changes reach RML on the next context update. For other collections, call
    /// <see cref="DirtyVariable"/> after changing membership or values.</remarks>
    public RmlDataModel BindLists<T>(string name, IReadOnlyList<IReadOnlyList<T>?> lists)
    {
        Guard();
        name = RmlUi.Name(name);
        ArgumentNullException.ThrowIfNull(lists);
        int kind = RmlProperty.ScalarKind<T>();
        return BindListTree(name, lists, new RmlDataTree(), inner =>
        {
            var row = inner.CreateDefinition();
            row.Children.Add(("", TreeDefinition.Scalar(kind, inner.Read, inner.Write, inner.CanRead)));
            return row;
        });
    }

    /// <summary>Binds a root array of lists whose items use a scalar definition registered for this model.</summary>
    /// <typeparam name="T">The registered managed scalar type.</typeparam>
    /// <param name="name">Name of the RML variable.</param>
    /// <param name="lists">The outer list. Null inner lists appear empty.</param>
    /// <returns>This model.</returns>
    /// <remarks>Item assignments require a decoder and a writable row. Observable membership changes reach RML
    /// on the next context update. For other collections, call <see cref="DirtyVariable"/> after mutation.</remarks>
    public RmlDataModel BindScalarLists<T>(string name, IReadOnlyList<IReadOnlyList<T>?> lists)
    {
        Guard();
        name = RmlUi.Name(name);
        ArgumentNullException.ThrowIfNull(lists);
        var tree = new RmlDataTree(registry: _registry);
        var definition = tree.GetRegisteredScalar<T>();
        return BindListTree(name, lists, tree, inner => inner.CreateDefinition(definition, tree));
    }

    private RmlDataModel BindListTree<T>(string name, IReadOnlyList<IReadOnlyList<T>?> lists, RmlDataTree tree,
        Func<TreeArrayLayout<IReadOnlyList<T>?, T>, TreeDefinition> createRow)
    {
        var outer = new TreeArrayLayout<IReadOnlyList<IReadOnlyList<T>?>, IReadOnlyList<T>?>(static items => items);
        var inner = new TreeArrayLayout<IReadOnlyList<T>?, T>(static items => items);
        var root = outer.CreateDefinition();
        root.Children.Add(("", createRow(inner)));
        tree.OnDispose(outer.Clear);
        tree.OnDispose(inner.Clear);
        tree.Configure(root, refresh =>
        {
            var entries = outer.Stage([lists], refresh);
            var rows = new IReadOnlyList<T>?[entries.Count];
            for (int i = 0; i < rows.Length; i++)
                rows[i] = entries[i].Value;
            inner.Stage(rows, refresh, index => outer.TryGetCurrentEntry(index, out var entry) &&
                ReferenceEquals(entry.Value, rows[index]));
        });
        AttachProperty(RmlProperty.FromTree(name, tree, ""));
        return this;
    }

    /// <summary>Binds an RML array whose items use a scalar definition registered for this model.</summary>
    /// <typeparam name="T">The registered managed scalar type.</typeparam>
    /// <param name="name">Name of the RML variable.</param>
    /// <param name="items">Collection retained for the lifetime of the binding.</param>
    /// <returns>This model.</returns>
    /// <remarks>Item assignments require a decoder and a mutable list. Observable collection changes
    /// reach RML on the next context update. For plain lists and arrays, call <see cref="DirtyVariable"/> after mutation.</remarks>
    public RmlDataModel BindScalars<T>(string name, IReadOnlyList<T> items)
    {
        Guard();
        name = RmlUi.Name(name);
        ArgumentNullException.ThrowIfNull(items);
        var tree = new RmlDataTree(registry: _registry);
        var definition = tree.GetRegisteredScalar<T>();
        var layout = new TreeArrayLayout<IReadOnlyList<T>, T>(static source => source);
        tree.OnDispose(layout.Clear);
        tree.Configure(layout.CreateDefinition(definition, tree), refresh => layout.Stage([items], refresh));
        AttachProperty(RmlProperty.FromTree(name, tree, ""));
        return this;
    }

    /// <summary>Binds an RML array whose items can have different variant types.</summary>
    /// <param name="name">Name of the RML variable.</param>
    /// <param name="items">Collection retained for the lifetime of the binding.</param>
    /// <returns>This model.</returns>
    /// <remarks>Uses the same supported values as <see cref="BindVariantFunc"/>, including null for an empty variant.
    /// Item assignments require a writable <see cref="IList{T}"/> of object values or an array
    /// whose actual element type accepts the assigned value.
    /// Observable collection changes reach RML on the next context update. For other collections, call
    /// <see cref="DirtyVariable"/> after mutation.</remarks>
    public RmlDataModel BindVariants(string name, IReadOnlyList<object?> items)
    {
        Guard();
        name = RmlUi.Utf8Text(RmlUi.Name(name), nameof(name));
        ArgumentNullException.ThrowIfNull(items);
        var tree = new RmlDataTree();
        var layout = new TreeArrayLayout<IReadOnlyList<object?>, object?>(static source => source);
        tree.OnDispose(layout.Clear);
        tree.Configure(TreeDefinition.VariantArray(layout), refresh => layout.Stage([items], refresh));
        AttachProperty(RmlProperty.FromTree(name, tree, ""));
        return this;
    }
}

internal sealed partial class RmlProperty
{
    internal IRmlCollection? Collection { get; private init; }

    internal static RmlProperty FromList<T>(string name, string member, Func<IReadOnlyList<T>?> get)
    {
        var kind = ScalarKind<T>();
        var items = new RmlCollection<T>(get);
        var property = new RmlProperty(name, member, kind, items.Read, items.Write)
        {
            Collection = items,
            CanReadIndexed = items.HasIndex
        };
        items.Changed = () => Volatile.Write(ref property.Pending, 1);
        return property;
    }
}

internal interface IRmlCollection : IDisposable
{
    int Refresh();
}

internal class RmlCollection<T>(Func<IReadOnlyList<T>?> get) : IRmlCollection
{
    private IReadOnlyList<T> _items = Array.Empty<T>();
    private bool _membershipChanged;
    internal Action? Changed { get; set; }

    // Refresh on registration and invalidation only. The property can be replaced
    // independently of changes raised by the collection itself.
    public int Refresh()
    {
        var next = get() ?? Array.Empty<T>();
        bool replaced = !ReferenceEquals(next, _items);
        if (replaced || _membershipChanged || next is not INotifyCollectionChanged)
        {
            RefreshItems(next);
            _membershipChanged = false;
        }
        if (replaced)
        {
            if (_items is INotifyCollectionChanged previous) previous.CollectionChanged -= OnChanged;
            _items = next;
            if (_items is INotifyCollectionChanged current) current.CollectionChanged += OnChanged;
        }
        return _items.Count;
    }

    protected virtual void RefreshItems(IReadOnlyList<T> items) { }

    private void OnChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        _membershipChanged = true;
        Changed?.Invoke();
    }

    internal T Read(int index) => _items[index];

    internal bool HasIndex(int index) => (uint)index < (uint)_items.Count;

    internal bool Write(int index, T value)
    {
        if (!HasIndex(index) || _items is not IList<T> list || (list.IsReadOnly && list is not T[])) return false;
        list[index] = value;
        return true;
    }

    public virtual void Dispose()
    {
        if (_items is INotifyCollectionChanged observable) observable.CollectionChanged -= OnChanged;
        _items = Array.Empty<T>();
        Changed = null;
    }
}
