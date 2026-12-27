using System.Collections.Specialized;
using System.ComponentModel;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Defines the named members of an RML structure using typed accessors.</summary>
/// <typeparam name="T">Reference type represented by this structure.</typeparam>
/// <remarks>Configure the schema when binding the model. The same schema is used for each item
/// in a collection. No reflection or dynamic code generation is required.</remarks>
public sealed class RmlStructure<T> where T : class
{
    private readonly RmlDataTree _tree;
    private readonly List<Action<IReadOnlyList<T>, TreeRefresh>> _refresh = [];
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);
    private IReadOnlyList<T> _items = Array.Empty<T>();
    internal TreeDefinition Definition { get; } = TreeDefinition.Structure();

    internal RmlStructure(RmlDataTree tree)
    {
        _tree = tree;
        tree.OnDispose(() => _items = Array.Empty<T>());
    }

    /// <summary>Adds a scalar member with an optional setter for two-way binding.</summary>
    /// <typeparam name="TValue">String, Boolean, integer, single or double.</typeparam>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Reads the member from its containing object.</param>
    /// <param name="set">Writes the member, or null for a read-only member.</param>
    public RmlStructure<T> Member<TValue>(string name, Func<T, TValue> get, Action<T, TValue>? set = null)
    {
        ArgumentNullException.ThrowIfNull(get);
        var kind = RmlProperty.ScalarKind<TValue>();
        Name(name);
        TValue Read(int index) => get(_items[index]);
        Func<int, TValue, bool>? write = set is null ? null : (index, value) =>
        {
            set(_items[index], value);
            return true;
        };
        Definition.Children.Add((name, TreeDefinition.Scalar(kind, Read, write)));
        return this;
    }

    /// <summary>Adds a nested non-null reference object as a named RML structure.</summary>
    public RmlStructure<T> Structure<TChild>(string name, Func<T, TChild> get, Action<RmlStructure<TChild>> configure)
        where TChild : class
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(configure);
        Name(name);
        var child = new RmlStructure<TChild>(_tree);
        configure(child);
        child.Validate();
        Definition.Children.Add((name, child.Definition));
        _refresh.Add((items, refresh) =>
        {
            var next = new TChild[items.Count];
            for (int i = 0; i < next.Length; i++) next[i] = get(items[i]);
            child.Stage(next, refresh);
        });
        return this;
    }

    /// <summary>Adds a nested scalar array. Null lists appear empty. Mutable lists accept item assignments.</summary>
    /// <typeparam name="TValue">String, Boolean, integer, single or double.</typeparam>
    public RmlStructure<T> Collection<TValue>(string name, Func<T, IReadOnlyList<TValue>?> get)
    {
        ArgumentNullException.ThrowIfNull(get);
        int kind = RmlProperty.ScalarKind<TValue>();
        Name(name);
        var layout = new TreeArrayLayout<T, TValue>(get);
        _tree.OnDispose(layout.Clear);
        var node = layout.CreateDefinition();
        node.Children.Add(("", TreeDefinition.Scalar(kind, layout.Read, layout.Write)));
        Definition.Children.Add((name, node));
        _refresh.Add((items, refresh) => layout.Stage(items, refresh));
        return this;
    }

    /// <summary>Adds a nested collection of non-null reference objects, each with the specified schema.</summary>
    public RmlStructure<T> Collection<TChild>(string name, Func<T, IReadOnlyList<TChild>?> get,
        Action<RmlStructure<TChild>> configure) where TChild : class
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(configure);
        Name(name);
        var child = new RmlStructure<TChild>(_tree);
        configure(child);
        child.Validate();
        var layout = new TreeArrayLayout<T, TChild>(get);
        _tree.OnDispose(layout.Clear);
        var node = layout.CreateDefinition();
        node.Children.Add(("", child.Definition));
        Definition.Children.Add((name, node));
        _refresh.Add((items, refresh) =>
        {
            var entries = layout.Stage(items, refresh);
            var next = new TChild[entries.Count];
            for (int i = 0; i < next.Length; i++) next[i] = entries[i].Value;
            child.Stage(next, refresh);
        });
        return this;
    }

    /// <summary>Applies this type's reusable context-wide schema to this structure.</summary>
    public RmlStructure<T> UseRegisteredSchema()
    {
        _tree.RequireConfiguring();
        _tree.ApplyRegistered(this);
        return this;
    }

    /// <summary>Adds a nested reference object using the context-wide schema registered for its type.</summary>
    public RmlStructure<T> Structure<TChild>(string name, Func<T, TChild> get) where TChild : class =>
        Structure(name, get, static schema => schema.UseRegisteredSchema());

    /// <summary>Adds a nested object collection using the context-wide schema registered for its item type.</summary>
    public RmlStructure<T> CollectionOfStructures<TChild>(string name, Func<T, IReadOnlyList<TChild>?> get) where TChild : class =>
        Collection(name, get, static schema => schema.UseRegisteredSchema());
    private void Name(string name)
    {
        _tree.RequireConfiguring();
        RmlUi.Name(name);
        if (!_names.Add(name)) throw new ArgumentException($"Duplicate structure member '{name}'.", nameof(name));
    }

    internal void Validate()
    {
        if (Definition.Children.Count == 0) throw new ArgumentException("A structure must declare at least one member.");
    }

    internal void Stage(IReadOnlyList<T> items, TreeRefresh refresh)
    {
        foreach (var item in items)
        {
            if (item is null) throw new ArgumentException("A bound structure cannot be null.");
            refresh.Observe(item);
        }
        foreach (var child in _refresh) child(items, refresh);
        refresh.Publish.Add(() => _items = items);
    }
}

public sealed partial class RmlDataModel
{
    /// <summary>Binds a structure containing scalars, other structures and collections of any declared depth.</summary>
    /// <param name="name">Root RML variable name.</param>
    /// <param name="source">Non-null object retained for the model's lifetime.</param>
    /// <param name="configure">Declares the schema using typed member accessors.</param>
    /// <returns>This model.</returns>
    /// <remarks>Changes from nested <see cref="INotifyPropertyChanged"/> and <see cref="INotifyCollectionChanged"/>
    /// sources reach RML on the next context update. For other sources, call <see cref="DirtyVariable"/>.</remarks>
    public RmlDataModel BindStructure<T>(string name, T source, Action<RmlStructure<T>> configure) where T : class
    {
        Guard();
        RmlUi.Name(name);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(configure);
        AttachProperty(RmlProperty.FromStructure(name, "", () => source, configure, _context));
        return this;
    }

    /// <summary>Binds a root collection of reference objects with nested members and collections.</summary>
    /// <param name="name">Root RML array name.</param>
    /// <param name="items">Collection retained for the model's lifetime.</param>
    /// <param name="configure">Declares the item schema using typed member accessors.</param>
    /// <returns>This model.</returns>
    /// <remarks>Collection and nested object changes are observed just as in <see cref="BindStructure{T}(string,T,Action{RmlStructure{T}})"/>.</remarks>
    public RmlDataModel BindStructures<T>(string name, IReadOnlyList<T> items, Action<RmlStructure<T>> configure) where T : class
    {
        Guard();
        RmlUi.Name(name);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(configure);
        AttachProperty(RmlProperty.FromStructures(name, "", () => items, configure, _context));
        return this;
    }

    private void AttachTree(RmlProperty property, RmlDataTree tree)
    {
        var ui = _context.Ui;
        try
        {
            long Add(TreeDefinition node)
            {
                var token = tree.Register(ui, node.Primary);
                var secondary = node.Secondary is null ? 0 : tree.Register(ui, node.Secondary);
                ui.Check(Native.ModelTreeNode(_id, token, node.Type, secondary,
                    node.Primary.Kind, node.Primary.Setter is not null));
                foreach (var (name, child) in node.Children)
                    ui.Check(Native.ModelTreeAdd(_id, token, Add(child), name));
                return token;
            }

            var root = Add(tree.Definition);
            ui.Check(Native.ModelTreeBind(_id, property.Token, root, property.Name));
        }
        catch
        {
            ui.Check(Native.ModelTreeCancel(_id));
            throw;
        }
    }
}

internal sealed partial class RmlProperty
{
    internal RmlDataTree? Tree { get; private init; }
    internal static RmlProperty FromStructure<T>(string name, string member, Func<T> get,
        Action<RmlStructure<T>> configure, RmlContext? context = null) where T : class
    {
        var tree = new RmlDataTree(context);
        var schema = new RmlStructure<T>(tree);
        configure(schema);
        schema.Validate();
        tree.Configure(schema.Definition, refresh => schema.Stage([get()], refresh));
        return FromTree(name, tree, member);
    }

    internal static RmlProperty FromStructures<T>(string name, string member, Func<IReadOnlyList<T>?> get,
        Action<RmlStructure<T>> configure, RmlContext? context = null) where T : class
    {
        var tree = new RmlDataTree(context);
        var schema = new RmlStructure<T>(tree);
        configure(schema);
        schema.Validate();
        var layout = new TreeArrayLayout<Func<IReadOnlyList<T>?>, T>(values => values());
        tree.OnDispose(layout.Clear);
        var root = layout.CreateDefinition();
        root.Children.Add(("", schema.Definition));
        tree.Configure(root, refresh =>
        {
            var entries = layout.Stage([get], refresh);
            var next = new T[entries.Count];
            for (int i = 0; i < next.Length; i++) next[i] = entries[i].Value;
            schema.Stage(next, refresh);
        });
        return FromTree(name, tree, member);
    }
    internal static RmlProperty FromTree(string name, RmlDataTree tree, string member)
    {
        var root = new RmlProperty(name, member, 0, null, null) { Collection = tree, Tree = tree };
        tree.Changed = () => Volatile.Write(ref root.Pending, 1);
        return root;
    }
}

internal sealed record TreeDefinition(int Type, RmlProperty Primary, RmlProperty? Secondary)
{
    internal List<(string Name, TreeDefinition Definition)> Children { get; } = [];
    internal static TreeDefinition Structure() => new(0, new("", "", 0, null, null), null);
    internal static TreeDefinition Array(Func<int, int> count, Func<int, int> start) =>
        new(1, new("", "", 1, count, null), new("", "", 1, start, null));
    internal static TreeDefinition Scalar<T>(int kind, Func<int, T> get, Func<int, T, bool>? set) =>
        new(2, new("", "", kind, get, set), null);
}

internal sealed class TreeRefresh
{
    internal HashSet<INotifyPropertyChanged> Properties { get; } = new(ReferenceEqualityComparer.Instance);
    internal HashSet<INotifyCollectionChanged> Collections { get; } = new(ReferenceEqualityComparer.Instance);
    internal List<Action> Publish { get; } = [];

    internal void Observe(object value)
    {
        if (value is INotifyPropertyChanged property) Properties.Add(property);
        if (value is INotifyCollectionChanged collection) Collections.Add(collection);
    }
}

internal sealed class RmlDataTree(RmlContext? context = null) : IRmlCollection
{
    private RmlContext? _schemaContext = context;
    private readonly HashSet<Type> _activeSchemas = [];

    internal void ApplyRegistered<T>(RmlStructure<T> schema) where T : class
    {
        var owner = _schemaContext ?? throw new InvalidOperationException("A context is required to resolve registered schemas.");
        if (!_activeSchemas.Add(typeof(T)))
            throw new InvalidOperationException($"The registered schema for {typeof(T).Name} is recursive.");
        try { owner.GetDataStructure<T>()(schema); }
        finally { _activeSchemas.Remove(typeof(T)); }
    }
    private Action<TreeRefresh>? _stage;
    private bool _configured;
    private readonly List<Action> _clear = [];
    private HashSet<INotifyPropertyChanged> _properties = new(ReferenceEqualityComparer.Instance);
    private HashSet<INotifyCollectionChanged> _collections = new(ReferenceEqualityComparer.Instance);
    private readonly List<long> _tokens = [];
    private RmlUi? _ui;
    internal Action? Changed { get; set; }
    internal TreeDefinition Definition { get; private set; } = null!;

    internal void RequireConfiguring()
    {
        if (_configured) throw new InvalidOperationException("The data structure schema is already bound.");
    }

    internal void Configure(TreeDefinition definition, Action<TreeRefresh> stage)
    {
        (Definition, _stage) = (definition, stage);
        _configured = true;
        _schemaContext = null; // No schema registry is needed after a native model definition has been constructed.
    }

    internal void OnDispose(Action clear) => _clear.Add(clear);

    internal long Register(RmlUi ui, RmlProperty property)
    {
        _ui = ui;
        var token = ui.RegisterProperty(property);
        _tokens.Add(token);
        return token;
    }

    public int Refresh()
    {
        // Stage the entire graph first. A getter failure must not publish half a new topology
        // or drop subscriptions to the previous valid graph.
        var next = new TreeRefresh();
        _stage!(next);
        foreach (var value in _properties)
            if (!next.Properties.Contains(value)) value.PropertyChanged -= PropertyChanged;
        foreach (var value in next.Properties)
            if (!_properties.Contains(value)) value.PropertyChanged += PropertyChanged;
        foreach (var value in _collections)
            if (!next.Collections.Contains(value)) value.CollectionChanged -= CollectionChanged;
        foreach (var value in next.Collections)
            if (!_collections.Contains(value)) value.CollectionChanged += CollectionChanged;
        _properties = next.Properties;
        _collections = next.Collections;
        foreach (var publish in next.Publish) publish();
        return 1;
    }

    private void PropertyChanged(object? sender, PropertyChangedEventArgs args) => Changed?.Invoke();
    private void CollectionChanged(object? sender, NotifyCollectionChangedEventArgs args) => Changed?.Invoke();

    public void Dispose()
    {
        foreach (var value in _properties) value.PropertyChanged -= PropertyChanged;
        foreach (var value in _collections) value.CollectionChanged -= CollectionChanged;
        _properties.Clear();
        _collections.Clear();
        if (_ui is { } ui)
            foreach (var token in _tokens) ui.Properties.Remove(token);
        _tokens.Clear();
        _ui = null;
        Changed = null;
        _stage = null;
        foreach (var clear in _clear) clear();
        _clear.Clear();
    }
}

internal sealed class TreeArrayLayout<T, TItem>(Func<T, IReadOnlyList<TItem>?> get)
{
    private (int Start, int Count)[] _ranges = [];
    private List<Entry> _entries = [];
    internal TreeDefinition CreateDefinition() => TreeDefinition.Array(index => _ranges[index].Count, index => _ranges[index].Start);

    internal readonly record struct Entry(IReadOnlyList<TItem> Items, int Index)
    {
        internal TItem Value => Items[Index];
        internal bool Write(TItem value)
        {
            if (Items is not IList<TItem> list || (list.IsReadOnly && list is not TItem[])) return false;
            list[Index] = value;
            return true;
        }
    }

    internal List<Entry> Stage(IReadOnlyList<T> parents, TreeRefresh refresh)
    {
        var ranges = new (int Start, int Count)[parents.Count];
        var entries = new List<Entry>();
        for (int i = 0; i < parents.Count; i++)
        {
            var items = get(parents[i]) ?? Array.Empty<TItem>();
            refresh.Observe(items);
            int count = items.Count;
            ranges[i] = (entries.Count, count);
            for (int j = 0; j < count; j++) entries.Add(new(items, j));
        }
        refresh.Publish.Add(() => (_ranges, _entries) = (ranges, entries));
        return entries;
    }

    internal void Clear()
    {
        _ranges = [];
        _entries.Clear();
    }

    internal TItem Read(int index) => _entries[index].Value;
    internal bool Write(int index, TItem value) => _entries[index].Write(value);
}
