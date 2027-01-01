using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.ExceptionServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Defines the named members of an RML structure using typed accessors.</summary>
/// <typeparam name="T">Reference type represented by this structure.</typeparam>
/// <remarks>Configure the schema when binding the model. The same schema is used for each item
/// in a collection. No reflection or dynamic code generation is required.</remarks>
public sealed class RmlStructure<T> where T : class
{
    private readonly RmlDataTree _tree;
    private readonly List<Action<IReadOnlyList<T>, TreeRefresh, Func<int, bool>?>> _refresh = [];
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);
    private IReadOnlyList<T> _items = Array.Empty<T>();
    private Func<int, bool>? _isCurrent;
    internal TreeDefinition Definition { get; } = TreeDefinition.Structure();

    internal RmlStructure(RmlDataTree tree)
    {
        _tree = tree;
        tree.OnDispose(() => (_items, _isCurrent) = (Array.Empty<T>(), null));
    }

    /// <summary>Adds a scalar member with an optional setter for two-way binding.</summary>
    /// <typeparam name="TValue">String, Boolean, integer, single or double.</typeparam>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Reads the member from its containing object.</param>
    /// <param name="set">Writes the member, or null for a read-only member.</param>
    public RmlStructure<T> Member<TValue>(string name, Func<T, TValue> get, Action<T, TValue>? set = null) =>
        MemberWithWriteResult(name, get, WrapWrite(set));

    internal RmlStructure<T> MemberWithWriteResult<TValue>(string name, Func<T, TValue> get, Func<T, TValue, bool>? set)
    {
        ArgumentNullException.ThrowIfNull(get);
        var kind = RmlProperty.ScalarKind<TValue>();
        Name(name);
        TValue Read(int index) => get(_items[index]);
        Func<int, TValue, bool>? write = set is null ? null : (index, value) => IsCurrent(index) && set(_items[index], value);
        Definition.Children.Add((name, TreeDefinition.Scalar(kind, Read, write, IsCurrent)));
        return this;
    }

    /// <summary>Adds a member that uses the model's registered scalar definition.</summary>
    /// <typeparam name="TValue">The managed type previously registered with <see cref="RmlDataModel.RegisterScalar{T,TValue}"/>.</typeparam>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Reads the member from its containing object.</param>
    /// <param name="set">Writes the member, or null for a read-only member.</param>
    /// <remarks>A writable member requires a decoder. Accessors run on the session thread and must avoid RmlUi re-entry.</remarks>
    public RmlStructure<T> MemberScalar<TValue>(string name, Func<T, TValue> get, Action<T, TValue>? set = null)
    {
        bool Write(T item, RegisteredScalar<TValue> definition, object? value, Func<bool> isCurrent)
        {
            return definition.Decode!(value, () => get(item), next =>
            {
                if (!isCurrent()) return false;
                set!(item, next);
                return true;
            });
        }

        return MemberScalarCore<TValue>(name, get, set is null ? null : Write);
    }

    internal RmlStructure<T> MemberScalarCore<TValue>(string name, Func<T, TValue> get,
        Func<T, RegisteredScalar<TValue>, object?, Func<bool>, bool>? write)
    {
        ArgumentNullException.ThrowIfNull(get);
        var definition = _tree.GetRegisteredScalar<TValue>();
        if (write is not null && definition.Decode is null)
            throw new ArgumentException("The registered scalar definition is read-only.", "set");
        Name(name);
        var slot = new IndexedScalarSlot(index => definition.Encode(get(_items[index])),
            write is null ? null : (index, value) => IsCurrent(index) && write(_items[index], definition, value, () => IsCurrent(index)), IsCurrent);
        Definition.Children.Add((name, TreeDefinition.Scalar(definition.Token, slot)));
        return this;
    }

    /// <summary>Adds a scalar member whose RmlUi variant type can change between reads.</summary>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Returns a supported variant, including null for an empty variant.</param>
    /// <param name="set">Receives the exact assigned variant. Omit for read-only access.</param>
    /// <returns>This schema.</returns>
    /// <remarks>Uses the same supported values as <see cref="RmlDataModel.BindVariantFunc"/>.
    /// Accessors run on the session thread and must avoid RmlUi re-entry.</remarks>
    public RmlStructure<T> MemberVariant(string name, Func<T, object?> get, Action<T, object?>? set = null) =>
        MemberVariantWithWriteResult(name, get, WrapWrite(set));

    internal RmlStructure<T> MemberVariantWithWriteResult(string name, Func<T, object?> get, Func<T, object?, bool>? set)
    {
        ArgumentNullException.ThrowIfNull(get);
        name = RmlUi.Utf8Text(name, nameof(name));
        Name(name);
        object? Read(int index)
        {
            var value = get(_items[index]);
            return value is string text ? RmlUi.Utf8Text(text) : value;
        }

        Func<int, object?, bool>? write = set is null ? null : (index, value) => IsCurrent(index) && set(_items[index], value);
        Definition.Children.Add((name, TreeDefinition.Variant(new(Read, write, IsCurrent))));
        return this;
    }

    /// <summary>Adds an enum member with an optional setter and checked numeric assignments.</summary>
    /// <remarks>Reads use Int64, or UInt64 for an enum backed by ulong. Writes accept in-range whole numbers,
    /// Booleans and decimal integer text. Values need not name a declared enum member.</remarks>
    public RmlStructure<T> MemberEnum<TEnum>(string name, Func<T, TEnum> get, Action<T, TEnum>? set = null)
        where TEnum : struct, Enum =>
        MemberEnumWithWriteResult(name, get, WrapWrite(set));

    internal RmlStructure<T> MemberEnumWithWriteResult<TEnum>(string name, Func<T, TEnum> get, Func<T, TEnum, bool>? set)
        where TEnum : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(get);
        var type = typeof(TEnum);
        bool unsigned = Enum.GetUnderlyingType(type) == typeof(ulong);

        object Read(T item) => unsigned ? (object)Convert.ToUInt64(get(item)) : Convert.ToInt64(get(item));

        object? ParseInteger(string text)
        {
            const NumberStyles style = NumberStyles.AllowLeadingSign;
            if (unsigned)
                return ulong.TryParse(text, style, CultureInfo.InvariantCulture, out ulong value) ? value : null;
            return long.TryParse(text, style, CultureInfo.InvariantCulture, out long signed) ? signed : null;
        }

        bool Write(T item, object? value)
        {
            var integer = value switch
            {
                string text => ParseInteger(text),
                float number when !float.IsInteger(number) => null,
                double number when !double.IsInteger(number) => null,
                byte b => (int)b,
                sbyte b => (int)b,
                _ => value
            };
            if (unsigned)
                return RmlVariant.TryConvert(integer, out ulong wide) && set!(item, (TEnum)Enum.ToObject(type, wide));
            return RmlVariant.TryConvert(integer, out TEnum converted) && set!(item, converted);
        }

        return MemberVariantWithWriteResult(name, Read, set is null ? null : Write);
    }

    private static Func<T, TValue, bool>? WrapWrite<TValue>(Action<T, TValue>? set) =>
        set is null ? null : (item, value) =>
        {
            set(item, value);
            return true;
        };

    /// <summary>Adds a nested non-null reference object as a named RML structure.</summary>
    public RmlStructure<T> Structure<TChild>(string name, Func<T, TChild> get, Action<RmlStructure<TChild>> configure)
        where TChild : class
    {
        ArgumentNullException.ThrowIfNull(get);
        return AddStructure(name, (item, _) => get(item), configure, (item, child) => ReferenceEquals(get(item), child));
    }

    internal RmlStructure<T> AddStructure<TChild>(string name, Func<T, Func<bool>?, TChild> get,
        Action<RmlStructure<TChild>> configure, Func<T, TChild, bool>? ownsChild = null) where TChild : class
    {
        ArgumentNullException.ThrowIfNull(configure);
        Name(name);
        var child = new RmlStructure<TChild>(_tree);
        configure(child);
        child.Validate();
        Definition.Children.Add((name, child.Definition));
        _refresh.Add((items, refresh, parentIsCurrent) =>
        {
            var next = new TChild[items.Count];
            for (int i = 0; i < next.Length; i++)
            {
                int parentIndex = i;
                next[i] = get(items[i], parentIsCurrent is null ? null : () => parentIsCurrent(parentIndex));
            }
            child.Stage(next, refresh, ownsChild is null ? parentIsCurrent : index =>
                parentIsCurrent?.Invoke(index) != false && ownsChild(items[index], next[index]));
        });
        return this;
    }

    /// <summary>Adds a value-type property as a named RML structure.</summary>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Reads the value from its containing object.</param>
    /// <param name="configure">Declares the members exposed to RML.</param>
    /// <param name="replace">Stores the complete updated value. Required for writable members.</param>
    public RmlStructure<T> ValueStructure<TChild>(string name, Func<T, TChild> get,
        Action<RmlValueStructure<TChild>> configure, Action<T, TChild>? replace = null) where TChild : struct
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(configure);
        return AddStructure(name, (item, isCurrent) => RmlValueStructure<TChild>.Source.FromAccessors(
            () => get(item), replace is null ? null : value => replace(item, value), isCurrent),
            child => RmlValueStructure<TChild>.Configure(child, configure, replace is not null));
    }

    /// <summary>Adds a read-only value-type property using its registered context-wide structure schema.</summary>
    public RmlStructure<T> ValueStructure<TChild>(string name, Func<T, TChild> get) where TChild : struct =>
        ValueStructure(name, get, static schema => schema.UseRegisteredSchema());

    /// <summary>Adds a nested scalar array. Null lists appear empty. Mutable lists accept item assignments.</summary>
    /// <typeparam name="TValue">String, Boolean, integer, single or double.</typeparam>
    public RmlStructure<T> Collection<TValue>(string name, Func<T, IReadOnlyList<TValue>?> get) =>
        Collection(name, get, parentIsCurrent: null);

    internal RmlStructure<T> Collection<TValue>(string name, Func<T, IReadOnlyList<TValue>?> get, Func<T, bool>? parentIsCurrent)
    {
        ArgumentNullException.ThrowIfNull(get);
        int kind = RmlProperty.ScalarKind<TValue>();
        Name(name);
        var layout = new TreeArrayLayout<T, TValue>(get, parentIsCurrent);
        _tree.OnDispose(layout.Clear);
        var node = layout.CreateDefinition();
        node.Children.Add(("", TreeDefinition.Scalar(kind, layout.Read, layout.Write, layout.CanRead)));
        Definition.Children.Add((name, node));
        _refresh.Add((items, refresh, ancestorIsCurrent) => layout.Stage(items, refresh, ancestorIsCurrent));
        return this;
    }

    /// <summary>Adds a nested array whose items use a scalar definition registered for this model.</summary>
    /// <typeparam name="TValue">The registered managed scalar type.</typeparam>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Reads the collection from its containing object. Null collections appear empty.</param>
    /// <returns>This structure schema.</returns>
    /// <remarks>Item assignments require a decoder and a mutable list.</remarks>
    public RmlStructure<T> CollectionOfScalars<TValue>(string name, Func<T, IReadOnlyList<TValue>?> get)
    {
        ArgumentNullException.ThrowIfNull(get);
        var definition = _tree.GetRegisteredScalar<TValue>();
        Name(name);
        var layout = new TreeArrayLayout<T, TValue>(get);
        _tree.OnDispose(layout.Clear);
        Definition.Children.Add((name, layout.CreateDefinition(definition, _tree)));
        _refresh.Add((items, refresh, ancestorIsCurrent) => layout.Stage(items, refresh, ancestorIsCurrent));
        return this;
    }

    /// <summary>Adds a nested array whose items can have different RmlUi variant types.</summary>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Reads the collection from its containing object. Null collections appear empty.</param>
    /// <returns>This structure schema.</returns>
    /// <remarks>Uses the same supported values as <see cref="RmlDataModel.BindVariantFunc"/>.
    /// A writable list accepts item assignments. Typed arrays also require the value to fit their element type.
    /// The getter runs on the session thread and must avoid RmlUi re-entry.</remarks>
    public RmlStructure<T> CollectionOfVariants(string name, Func<T, IReadOnlyList<object?>?> get)
    {
        ArgumentNullException.ThrowIfNull(get);
        name = RmlUi.Utf8Text(name, nameof(name));
        Name(name);
        var layout = new TreeArrayLayout<T, object?>(get);
        _tree.OnDispose(layout.Clear);
        Definition.Children.Add((name, TreeDefinition.VariantArray(layout)));
        _refresh.Add((items, refresh, ancestorIsCurrent) => layout.Stage(items, refresh, ancestorIsCurrent));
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
        _refresh.Add((items, refresh, parentIsCurrent) =>
        {
            var entries = layout.Stage(items, refresh);
            var next = new TChild[entries.Count];
            for (int i = 0; i < next.Length; i++) next[i] = entries[i].Value;
            child.Stage(next, refresh, index =>
            {
                var entry = entries[index];
                return parentIsCurrent?.Invoke(entry.ParentIndex) != false &&
                    ReferenceEquals(get(items[entry.ParentIndex]), entry.Items) && entry.IsInBounds &&
                    ReferenceEquals(entry.Value, next[index]);
            });
        });
        return this;
    }

    /// <summary>Applies this type's reusable context-wide schema to this structure.</summary>
    public RmlStructure<T> UseRegisteredSchema()
    {
        ApplyRegisteredSchema(typeof(T), this);
        return this;
    }

    internal void ApplyRegisteredSchema<TSchema>(Type type, TSchema schema) => _tree.ApplyRegistered(type, schema);

    /// <summary>Adds a nested reference object using the context-wide schema registered for its type.</summary>
    public RmlStructure<T> Structure<TChild>(string name, Func<T, TChild> get) where TChild : class =>
        Structure(name, get, static schema => schema.UseRegisteredSchema());

    /// <summary>Adds a nested object collection using the context-wide schema registered for its item type.</summary>
    public RmlStructure<T> CollectionOfStructures<TChild>(string name, Func<T, IReadOnlyList<TChild>?> get) where TChild : class =>
        Collection(name, get, static schema => schema.UseRegisteredSchema());

    /// <summary>Adds a nested array of value-type structures with a shared item schema.</summary>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Reads the list from its containing object. A null list appears empty.</param>
    /// <param name="configure">Declares the members exposed for each item.</param>
    /// <returns>This structure schema.</returns>
    /// <remarks>A writable member computes a whole replacement from the current item in an array or writable list.
    /// Accessors must leave the list and the containing object unchanged during a write. Report list replacements
    /// and other external changes through observable notifications or <see cref="RmlDataModel.DirtyVariable"/>.</remarks>
    public RmlStructure<T> CollectionOfValueStructures<TChild>(string name, Func<T, IReadOnlyList<TChild>?> get,
        Action<RmlValueStructure<TChild>> configure) where TChild : struct =>
        CollectionOfValueStructures(name, get, configure, parentIsCurrent: null);

    internal RmlStructure<T> CollectionOfValueStructures<TChild>(string name, Func<T, IReadOnlyList<TChild>?> get,
        Action<RmlValueStructure<TChild>> configure, Func<T, bool>? parentIsCurrent) where TChild : struct
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(configure);
        Name(name);
        var child = new RmlStructure<RmlValueStructure<TChild>.Source>(_tree);
        RmlValueStructure<TChild>.Configure(child, configure, canReplace: true);
        child.Validate();
        var layout = new TreeArrayLayout<T, TChild>(get);
        _tree.OnDispose(layout.Clear);
        var node = layout.CreateDefinition();
        node.Children.Add(("", child.Definition));
        Definition.Children.Add((name, node));
        _refresh.Add((items, refresh, ancestorIsCurrent) =>
        {
            var entries = layout.Stage(items, refresh);
            var next = new RmlValueStructure<TChild>.Source[entries.Count];
            for (int i = 0; i < next.Length; i++)
            {
                var entry = entries[i];
                var parent = items[entry.ParentIndex];
                bool OwnsList() => ancestorIsCurrent?.Invoke(entry.ParentIndex) != false &&
                    parentIsCurrent?.Invoke(parent) != false && ReferenceEquals(get(parent), entry.Items);
                next[i] = new(() => entry.Value, () => entry.BeginUpdate(_tree, OwnsList),
                    () => OwnsList() && entry.IsInBounds);
            }
            child.Stage(next, refresh, index => next[index].IsCurrent?.Invoke() != false);
        });
        return this;
    }

    /// <summary>Adds a nested value-type array using the registered structure schema for its items.</summary>
    public RmlStructure<T> CollectionOfValueStructures<TChild>(string name, Func<T, IReadOnlyList<TChild>?> get)
        where TChild : struct => CollectionOfValueStructures(name, get, static schema => schema.UseRegisteredSchema());

    private void Name(string name)
    {
        _tree.RequireConfiguring();
        RmlUi.Utf8Text(RmlUi.Name(name), nameof(name));
        if (!_names.Add(name)) throw new ArgumentException($"Duplicate structure member '{name}'.", nameof(name));
    }

    internal void Validate()
    {
        if (Definition.Children.Count == 0) throw new ArgumentException("A structure must declare at least one member.");
    }

    internal void Stage(IReadOnlyList<T> items, TreeRefresh refresh, Func<int, bool>? isCurrent = null)
    {
        foreach (var item in items)
        {
            if (item is null) throw new ArgumentException("A bound structure cannot be null.");
            refresh.Observe(item);
        }
        foreach (var child in _refresh) child(items, refresh, isCurrent);
        refresh.Publish.Add(() => (_items, _isCurrent) = (items, isCurrent));
    }

    private bool IsCurrent(int index) => (uint)index < (uint)_items.Count && _isCurrent?.Invoke(index) != false;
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
        AttachProperty(RmlProperty.FromStructure(name, "", () => source, configure, _context, _registry));
        return this;
    }

    /// <summary>Binds a root structure whose reference can change while the model remains bound.</summary>
    /// <typeparam name="T">The type of the current non-null object.</typeparam>
    /// <param name="name">Root RML variable name.</param>
    /// <param name="get">Gets the current object on the session thread. The getter must not re-enter RmlUi.</param>
    /// <param name="configure">Declares the schema using typed member accessors.</param>
    /// <returns>This model.</returns>
    /// <remarks>Call <see cref="DirtyVariable"/> when the current object changes. After a successful refresh,
    /// existing RML and native variable addresses use the new object and observe its notifications.
    /// A failed refresh keeps the previous object bound.</remarks>
    public RmlDataModel BindStructureFunc<T>(string name, Func<T> get, Action<RmlStructure<T>> configure) where T : class
    {
        Guard();
        RmlUi.Name(name);
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(configure);
        AttachProperty(RmlProperty.FromStructure(name, "", get, configure, _context, _registry));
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
        AttachProperty(RmlProperty.FromStructures(name, "", () => items, configure, _context, _registry));
        return this;
    }

    private void AttachTree(RmlProperty property, RmlDataTree tree)
    {
        var ui = _context.Ui;
        try
        {
            long Add(TreeDefinition node)
            {
                if (node.VariantScalar is { } variant)
                {
                    var variantToken = tree.Register(ui, variant);
                    ui.Check(Native.ModelTreeVariantScalar(_id, variantToken,
                        Callbacks.ReadIndexedScalarCallback, variant.Set is null ? 0u : Callbacks.WriteIndexedScalarCallback));
                    return variantToken;
                }

                if (node.RegisteredScalar is { } scalar)
                {
                    var scalarToken = tree.Register(ui, scalar.Slot);
                    ui.Check(Native.ModelTreeRegisteredScalar(_id, scalarToken, scalar.Definition,
                        Callbacks.ReadIndexedScalarCallback, scalar.Slot.Set is null ? 0u : Callbacks.WriteIndexedScalarCallback));
                    return scalarToken;
                }

                var primary = node.Primary!;
                var token = tree.Register(ui, primary);
                var secondary = node.Secondary is null ? 0 : tree.Register(ui, node.Secondary);
                ui.Check(Native.ModelTreeNode(_id, token, node.Type, secondary,
                    primary.Kind, primary.Setter is not null));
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
        Action<RmlStructure<T>> configure, RmlContext? context = null, RmlDataModelRegistry? registry = null) where T : class
    {
        var tree = new RmlDataTree(context, registry);
        var schema = new RmlStructure<T>(tree);
        configure(schema);
        schema.Validate();
        tree.Configure(schema.Definition, refresh => schema.Stage([get()], refresh));
        return FromTree(name, tree, member);
    }

    internal static RmlProperty FromStructures<T>(string name, string member, Func<IReadOnlyList<T>?> get,
        Action<RmlStructure<T>> configure, RmlContext? context = null, RmlDataModelRegistry? registry = null) where T : class
    {
        var tree = new RmlDataTree(context, registry);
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
            schema.Stage(next, refresh, index =>
            {
                var entry = entries[index];
                return ReferenceEquals(get(), entry.Items) && entry.IsInBounds && ReferenceEquals(entry.Value, next[index]);
            });
        });
        return FromTree(name, tree, member);
    }
    internal static RmlProperty FromValueStructures<T>(string name, string member, Func<IReadOnlyList<T>?> get,
        Action<RmlValueStructure<T>> configure, RmlContext? context = null, RmlDataModelRegistry? registry = null) where T : struct
    {
        var tree = new RmlDataTree(context, registry);
        var schema = new RmlStructure<RmlValueStructure<T>.Source>(tree);
        RmlValueStructure<T>.Configure(schema, configure, canReplace: true);
        schema.Validate();
        var layout = new TreeArrayLayout<Func<IReadOnlyList<T>?>, T>(static values => values());
        tree.OnDispose(layout.Clear);
        var root = layout.CreateDefinition();
        root.Children.Add(("", schema.Definition));
        tree.Configure(root, refresh =>
        {
            var entries = layout.Stage([get], refresh);
            var next = new RmlValueStructure<T>.Source[entries.Count];
            for (int i = 0; i < next.Length; i++)
            {
                var entry = entries[i];
                bool OwnsList() => ReferenceEquals(get(), entry.Items);
                next[i] = new(() => entry.Value, () => entry.BeginUpdate(tree, OwnsList),
                    () => OwnsList() && entry.IsInBounds);
            }
            schema.Stage(next, refresh, index => next[index].IsCurrent?.Invoke() != false);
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

internal sealed record TreeDefinition(int Type, RmlProperty? Primary, RmlProperty? Secondary)
{
    internal List<(string Name, TreeDefinition Definition)> Children { get; } = [];
    internal (long Definition, IndexedScalarSlot Slot)? RegisteredScalar { get; private init; }
    internal IndexedScalarSlot? VariantScalar { get; private init; }
    internal static TreeDefinition Structure() => new(0, new("", "", 0, null, null), null);
    internal static TreeDefinition Array(Func<int, int> count, Func<int, int> start) =>
        new(1, new("", "", 1, count, null), new("", "", 1, start, null));
    internal static TreeDefinition Scalar<T>(int kind, Func<int, T> get, Func<int, T, bool>? set,
        Func<int, bool>? canRead = null) => new(2, new("", "", kind, get, set) { CanReadIndexed = canRead }, null);
    internal static TreeDefinition Scalar(long definition, IndexedScalarSlot slot) =>
        new(2, null, null) { RegisteredScalar = (definition, slot) };
    internal static TreeDefinition Variant(IndexedScalarSlot slot) => new(2, null, null) { VariantScalar = slot };

    internal static TreeDefinition VariantArray<TParent>(TreeArrayLayout<TParent, object?> layout)
    {
        object? Read(int index)
        {
            var value = layout.Read(index);
            return value is string text ? RmlUi.Utf8Text(text) : value;
        }

        bool Write(int index, object? value)
        {
            if (!layout.TryGetCurrentEntry(index, out var entry) || entry.WritableList is not { } list) return false;
            // A covariant array can implement IList<object?> without being able to store every variant.
            if (list is Array array && value is not null && !array.GetType().GetElementType()!.IsInstanceOfType(value))
                return false;
            list[entry.Index] = value;
            return true;
        }

        var node = layout.CreateDefinition();
        node.Children.Add(("", Variant(new(Read, Write, layout.CanRead))));
        return node;
    }
}

internal sealed record IndexedScalarSlot(Func<int, object?> Get, Func<int, object?, bool>? Set, Func<int, bool>? CanRead = null);

public sealed partial class RmlUi
{
    internal Dictionary<long, IndexedScalarSlot> IndexedScalarSlots { get; } = [];

    internal long RegisterIndexedScalar(IndexedScalarSlot slot)
    {
        var token = checked(++_nextPropertyId);
        IndexedScalarSlots.Add(token, slot);
        return token;
    }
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

internal sealed class RmlDataTree(RmlContext? context = null, RmlDataModelRegistry? registry = null) : IRmlCollection
{
    private RmlContext? _schemaContext = context;
    private RmlDataModelRegistry? _scalarRegistry = registry;
    private readonly HashSet<Type> _activeSchemas = [];

    internal void ApplyRegistered<TSchema>(Type type, TSchema schema)
    {
        RequireConfiguring();
        var owner = _schemaContext ?? throw new InvalidOperationException("A context is required to resolve registered schemas.");
        if (!_activeSchemas.Add(type))
            throw new InvalidOperationException($"The registered schema for {type.Name} is recursive.");
        try { owner.GetDataStructure<TSchema>(type)(schema); }
        finally { _activeSchemas.Remove(type); }
    }
    private Action<TreeRefresh>? _stage;
    private bool _configured;
    private readonly List<Action> _clear = [];
    private HashSet<INotifyPropertyChanged> _properties = new(ReferenceEqualityComparer.Instance);
    private HashSet<INotifyCollectionChanged> _collections = new(ReferenceEqualityComparer.Instance);
    private readonly List<long> _tokens = [];
    private readonly List<long> _scalarTokens = [];
    private RmlUi? _ui;
    private long _collectionVersion;
    internal Action? Changed { get; set; }
    internal TreeDefinition Definition { get; private set; } = null!;
    internal long CollectionVersion => Volatile.Read(ref _collectionVersion);

    internal void RequireConfiguring()
    {
        if (_configured) throw new InvalidOperationException("The data structure schema is already bound.");
    }

    internal RegisteredScalar<T> GetRegisteredScalar<T>()
    {
        RequireConfiguring();
        if (_scalarRegistry?.ScalarDefinitions.GetValueOrDefault(typeof(T)) is RegisteredScalar<T> definition)
            return definition;
        throw new InvalidOperationException($"No scalar definition for {typeof(T)} is registered in this model's registry.");
    }

    internal void Configure(TreeDefinition definition, Action<TreeRefresh> stage)
    {
        (Definition, _stage) = (definition, stage);
        _configured = true;
        _schemaContext = null; // No schema registry is needed after a native model definition has been constructed.
        _scalarRegistry = null;
    }

    internal void OnDispose(Action clear) => _clear.Add(clear);

    internal long Register(RmlUi ui, RmlProperty property)
    {
        _ui = ui;
        var token = ui.RegisterProperty(property);
        _tokens.Add(token);
        return token;
    }

    internal long Register(RmlUi ui, IndexedScalarSlot slot)
    {
        _ui = ui;
        var token = ui.RegisterIndexedScalar(slot);
        _scalarTokens.Add(token);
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
    private void CollectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        Interlocked.Increment(ref _collectionVersion);
        Changed?.Invoke();
    }

    public void Dispose()
    {
        var properties = _properties;
        var collections = _collections;
        _properties = new(ReferenceEqualityComparer.Instance);
        _collections = new(ReferenceEqualityComparer.Instance);
        if (_ui is { } ui)
        {
            foreach (var token in _tokens) ui.Properties.Remove(token);
            foreach (var token in _scalarTokens) ui.IndexedScalarSlots.Remove(token);
        }
        _tokens.Clear();
        _scalarTokens.Clear();
        _ui = null;
        Changed = null;
        _stage = null;
        Definition = null!;
        foreach (var clear in _clear) clear();
        _clear.Clear();

        Exception? failure = null;
        foreach (var value in properties)
        {
            try { value.PropertyChanged -= PropertyChanged; }
            catch (Exception error) { failure ??= error; }
        }
        foreach (var value in collections)
        {
            try { value.CollectionChanged -= CollectionChanged; }
            catch (Exception error) { failure ??= error; }
        }
        if (failure is not null) ExceptionDispatchInfo.Throw(failure);
    }
}

internal delegate bool TryUpdateTreeValue<T>(T current, out T replacement);
internal delegate bool ReplaceTreeValue<T>(TryUpdateTreeValue<T> update);

internal sealed class TreeArrayLayout<T, TItem>(Func<T, IReadOnlyList<TItem>?> get, Func<T, bool>? parentIsCurrent = null)
{
    private (int Start, int Count)[] _ranges = [];
    private List<Entry> _entries = [];
    private IReadOnlyList<T>? _parents;
    private Func<int, bool>? _ancestorIsCurrent;
    internal TreeDefinition CreateDefinition() => TreeDefinition.Array(index => _ranges[index].Count, index => _ranges[index].Start);

    internal TreeDefinition CreateDefinition(RegisteredScalar<TItem> definition, RmlDataTree tree)
    {
        var node = CreateDefinition();
        var decode = definition.Decode;
        bool WriteValue(int index, object? value)
        {
            if (!TryGetCurrentEntry(index, out var entry)) return false;
            if (definition.ReadsCurrentOnWrite)
            {
                var write = entry.BeginUpdate(tree, () => OwnsEntry(entry));
                return write is not null && write((TItem current, out TItem replacement) =>
                    definition.TryDecode(value, () => current, out replacement));
            }
            if (entry.WritableList is not { } list) return false;
            bool Apply(TItem result)
            {
                if (!OwnsEntry(entry)) return false;
                list[entry.Index] = result;
                return true;
            }
            return decode!(value, () => entry.Value, Apply);
        }

        var slot = new IndexedScalarSlot(index => definition.Encode(Read(index)), decode is null ? null : WriteValue, CanRead);
        node.Children.Add(("", TreeDefinition.Scalar(definition.Token, slot)));
        return node;
    }

    internal readonly record struct Entry(IReadOnlyList<TItem> Items, int Index, int ParentIndex)
    {
        internal TItem Value => Items[Index];
        internal bool IsInBounds => (uint)Index < (uint)Items.Count;
        internal IList<TItem>? WritableList =>
            Items is IList<TItem> list && (!list.IsReadOnly || list is TItem[]) ? list : null;
        internal bool Write(TItem value)
        {
            if (WritableList is not { } list) return false;
            list[Index] = value;
            return true;
        }

        internal ReplaceTreeValue<TItem>? BeginUpdate(RmlDataTree tree, Func<bool>? ownsList = null)
        {
            if (WritableList is not { } list || ownsList?.Invoke() == false) return null;
            int index = Index;
            int count = list.Count;
            if ((uint)index >= (uint)count) return null;
            long version = tree.CollectionVersion;
            TItem original = list[index];

            bool IsCurrent() => ownsList?.Invoke() != false && tree.CollectionVersion == version && list.Count == count &&
                EqualityComparer<TItem>.Default.Equals(original, list[index]) &&
                tree.CollectionVersion == version && list.Count == count;

            return update =>
            {
                if (!IsCurrent() || !update(original, out TItem replacement) || !IsCurrent()) return false;
                list[index] = replacement;
                return true;
            };
        }
    }

    internal List<Entry> Stage(IReadOnlyList<T> parents, TreeRefresh refresh, Func<int, bool>? ancestorIsCurrent = null)
    {
        var ranges = new (int Start, int Count)[parents.Count];
        var entries = new List<Entry>();
        for (int i = 0; i < parents.Count; i++)
        {
            var items = get(parents[i]) ?? Array.Empty<TItem>();
            refresh.Observe(items);
            int count = items.Count;
            ranges[i] = (entries.Count, count);
            for (int j = 0; j < count; j++) entries.Add(new(items, j, i));
        }
        refresh.Publish.Add(() =>
        {
            (_ranges, _entries) = (ranges, entries);
            _parents = parents;
            _ancestorIsCurrent = ancestorIsCurrent;
        });
        return entries;
    }

    internal void Clear()
    {
        _ranges = [];
        _entries.Clear();
        _parents = null;
        _ancestorIsCurrent = null;
    }

    internal TItem Read(int index) => _entries[index].Value;
    internal bool Write(int index, TItem value) => TryGetCurrentEntry(index, out var entry) && entry.Write(value);

    // A failed refresh retains the published list. It remains readable unless the list itself lost the item.
    internal bool CanRead(int index) => (uint)index < (uint)_entries.Count && _entries[index].IsInBounds;

    private bool OwnsEntry(Entry entry)
    {
        var index = entry.ParentIndex;
        if (_ancestorIsCurrent?.Invoke(index) == false) return false;
        var parent = _parents![index];
        return parentIsCurrent?.Invoke(parent) != false && ReferenceEquals(get(parent), entry.Items) && entry.IsInBounds;
    }

    internal bool TryGetCurrentEntry(int index, out Entry entry)
    {
        entry = default;
        if ((uint)index >= (uint)_entries.Count) return false;
        entry = _entries[index];
        return OwnsEntry(entry);
    }
}
