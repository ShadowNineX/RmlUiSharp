namespace RmlUiSharp;

/// <summary>Defines scalar, nested value and array members of a structure bound to an RML model.</summary>
/// <typeparam name="T">The value type stored by the application.</typeparam>
/// <remarks>Writing a scalar member computes a replacement from the current structure value.
/// Assigning an item in a mutable collection changes the list directly.
/// Configure the schema when binding the model or register it with
/// <see cref="RmlContext.RegisterDataValueStructure{T}"/> for reuse.</remarks>
public sealed class RmlValueStructure<T> where T : struct
{
    private RmlStructure<Source>? _schema;
    private readonly bool _canReplace;

    private RmlValueStructure(RmlStructure<Source> schema, bool canReplace) =>
        (_schema, _canReplace) = (schema, canReplace);

    /// <summary>Adds a built-in scalar member.</summary>
    /// <typeparam name="TValue">String, Boolean, integer, single or double.</typeparam>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Reads the member from the current value.</param>
    /// <param name="update">Returns the updated structure value. Omit for read-only access.</param>
    public RmlValueStructure<T> Member<TValue>(string name, Func<T, TValue> get, Func<T, TValue, T>? update = null)
    {
        ArgumentNullException.ThrowIfNull(get);
        var beginWrite = Setter(update);
        Schema.MemberWithWriteResult(name, source => get(source.Get()),
            beginWrite is null ? null : (source, value) => beginWrite(source)?.Invoke(value) == true);
        return this;
    }

    /// <summary>Adds a member that uses a scalar definition registered in the owning context.</summary>
    /// <typeparam name="TValue">The registered managed scalar type.</typeparam>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Reads the member from the current value.</param>
    /// <param name="update">Returns the updated structure value. A writable member requires a decoder.</param>
    public RmlValueStructure<T> MemberScalar<TValue>(string name, Func<T, TValue> get, Func<T, TValue, T>? update = null)
    {
        ArgumentNullException.ThrowIfNull(get);
        var plainWrite = Setter(update);

        bool Write(Source source, RegisteredScalar<TValue> definition, object? value, Func<bool> _)
        {
            if (!definition.ReadsCurrentOnWrite)
                return plainWrite!(source) is { } apply && definition.Decode!(value, () => get(source.Get()), apply);

            if (source.BeginUpdate() is not { } write) return false;
            return write((T parent, out T replacement) =>
            {
                if (!definition.TryDecode(value, () => get(parent), out var member))
                {
                    replacement = default;
                    return false;
                }
                replacement = update!(parent, member);
                return true;
            });
        }

        Schema.MemberScalarCore<TValue>(name, source => get(source.Get()), plainWrite is null ? null : Write);
        return this;
    }

    /// <summary>Adds a member whose RmlUi variant type can change between reads.</summary>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Returns a supported variant, including null for an empty variant.</param>
    /// <param name="update">Receives the exact assigned variant and returns the complete updated structure. Omit for read-only access.</param>
    /// <returns>This schema.</returns>
    /// <remarks>Uses the same supported values as <see cref="RmlDataModel.BindVariantFunc"/>.
    /// Accessors run on the session thread and must avoid RmlUi re-entry.</remarks>
    public RmlValueStructure<T> MemberVariant(string name, Func<T, object?> get, Func<T, object?, T>? update = null)
    {
        ArgumentNullException.ThrowIfNull(get);
        var beginWrite = Setter(update);
        Schema.MemberVariantWithWriteResult(name, source => get(source.Get()),
            beginWrite is null ? null : (source, value) => beginWrite(source)?.Invoke(value) == true);
        return this;
    }

    /// <summary>Adds an enum member with checked numeric assignments and an optional whole-structure update.</summary>
    /// <remarks>Reads use Int64, or UInt64 for an enum backed by ulong. Writes accept in-range whole numbers,
    /// Booleans and decimal integer text. Values need not name a declared enum member.</remarks>
    public RmlValueStructure<T> MemberEnum<TEnum>(string name, Func<T, TEnum> get, Func<T, TEnum, T>? update = null)
        where TEnum : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(get);
        var beginWrite = Setter(update);
        Schema.MemberEnumWithWriteResult(name, source => get(source.Get()),
            beginWrite is null ? null : (source, value) => beginWrite(source)?.Invoke(value) == true);
        return this;
    }

    /// <summary>Adds a nested value-type structure as a named RML member.</summary>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Reads the child from the current parent value.</param>
    /// <param name="configure">Declares the child members exposed to RML.</param>
    /// <param name="update">Returns the updated parent value. Required for writable child members.</param>
    public RmlValueStructure<T> ValueStructure<TChild>(string name, Func<T, TChild> get,
        Action<RmlValueStructure<TChild>> configure, Func<T, TChild, T>? update = null) where TChild : struct
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(configure);
        ValidateUpdate(update);
        Schema.AddStructure(name, (source, _) =>
        {
            ReplaceTreeValue<TChild>? BeginUpdate()
            {
                if (update is null || source.BeginUpdate() is not { } write) return null;
                return apply => write((T parent, out T replacement) =>
                {
                    if (!apply(get(parent), out var child))
                    {
                        replacement = default;
                        return false;
                    }
                    replacement = update(parent, child);
                    return true;
                });
            }

            return new RmlValueStructure<TChild>.Source(() => get(source.Get()), BeginUpdate, source.IsCurrent);
        }, child => RmlValueStructure<TChild>.Configure(child, configure, update is not null));
        return this;
    }

    /// <summary>Adds a read-only child value using its registered context-wide structure schema.</summary>
    public RmlValueStructure<T> ValueStructure<TChild>(string name, Func<T, TChild> get) where TChild : struct =>
        ValueStructure(name, get, static schema => schema.UseRegisteredSchema());

    /// <summary>Adds a nested scalar array. Null lists appear empty.</summary>
    /// <typeparam name="TValue">String, Boolean, integer, single or double.</typeparam>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Reads the list from the current value.</param>
    /// <returns>This structure schema.</returns>
    /// <remarks>Mutable lists accept item assignments without replacing the containing value.
    /// The getter should return the same list until the model refreshes.
    /// Report list replacements and other external changes through observable notifications or
    /// <see cref="RmlDataModel.DirtyVariable"/>.</remarks>
    public RmlValueStructure<T> Collection<TValue>(string name, Func<T, IReadOnlyList<TValue>?> get)
    {
        ArgumentNullException.ThrowIfNull(get);
        Schema.Collection(name, source => get(source.Get()), static source => source.IsCurrent?.Invoke() != false);
        return this;
    }

    /// <summary>Adds a nested array of value-type structures held by the current parent value.</summary>
    /// <param name="name">RML member name.</param>
    /// <param name="get">Reads the list from the current parent value. A null list appears empty.</param>
    /// <param name="configure">Declares the members exposed for each item.</param>
    /// <returns>This structure schema.</returns>
    /// <remarks>Item writes replace the current item in a writable list and do not require replacing the parent.
    /// Accessors must leave the list and the containing value unchanged during a write. Report list replacements
    /// and other external changes through observable notifications or <see cref="RmlDataModel.DirtyVariable"/>.</remarks>
    public RmlValueStructure<T> CollectionOfValueStructures<TChild>(string name, Func<T, IReadOnlyList<TChild>?> get,
        Action<RmlValueStructure<TChild>> configure) where TChild : struct
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(configure);
        Schema.CollectionOfValueStructures(name, source => get(source.Get()), configure,
            static source => source.IsCurrent?.Invoke() != false);
        return this;
    }

    /// <summary>Adds a nested value-type array using the registered structure schema for its items.</summary>
    public RmlValueStructure<T> CollectionOfValueStructures<TChild>(string name, Func<T, IReadOnlyList<TChild>?> get)
        where TChild : struct => CollectionOfValueStructures(name, get, static schema => schema.UseRegisteredSchema());

    /// <summary>Applies this value type's reusable context-wide schema to this structure.</summary>
    public RmlValueStructure<T> UseRegisteredSchema()
    {
        Schema.ApplyRegisteredSchema(typeof(T), this);
        return this;
    }

    private RmlStructure<Source> Schema =>
        _schema ?? throw new InvalidOperationException("The value structure schema is already configured.");

    private Func<Source, Func<TValue, bool>?>? Setter<TValue>(Func<T, TValue, T>? update)
    {
        if (update is null) return null;
        ValidateUpdate(update);
        return source => source.BeginUpdate() is { } write
            ? value => write((T current, out T replacement) => { replacement = update(current, value); return true; })
            : null;
    }

    private void ValidateUpdate(Delegate? update)
    {
        if (update is not null && !_canReplace)
            throw new ArgumentException("A writable member requires a structure replacement callback.", nameof(update));
    }

    internal static void Configure(RmlStructure<Source> schema, Action<RmlValueStructure<T>> configure, bool canReplace)
    {
        var valueSchema = new RmlValueStructure<T>(schema, canReplace);
        try { configure(valueSchema); }
        finally { valueSchema._schema = null; }
    }

    // A descendant can use a mutable list even when the current value itself cannot be replaced.
    internal sealed record Source(Func<T> Get, Func<ReplaceTreeValue<T>?> BeginUpdate, Func<bool>? IsCurrent = null)
    {
        internal static Source FromAccessors(Func<T> get, Action<T>? replace, Func<bool>? isCurrent = null)
        {
            bool Update(TryUpdateTreeValue<T> update)
            {
                if (isCurrent?.Invoke() == false || !update(get(), out var replacement) || isCurrent?.Invoke() == false)
                    return false;
                replace!(replacement);
                return true;
            }

            return new(get, () => replace is null ? null : Update, isCurrent);
        }
    }
}

public sealed partial class RmlDataModel
{
    /// <summary>Binds a value-type structure as a root RML variable.</summary>
    /// <typeparam name="T">The structure's managed value type.</typeparam>
    /// <param name="name">Root RML variable name.</param>
    /// <param name="get">Obtains the current structure value.</param>
    /// <param name="configure">Declares the members exposed to RML.</param>
    /// <param name="replace">Stores the whole updated structure value. Required for writable members.</param>
    /// <returns>This model.</returns>
    /// <remarks>Getters and replacement callbacks run on the session thread and must avoid RmlUi re-entry.
    /// Call <see cref="DirtyVariable"/> after making changes outside the binding.</remarks>
    public RmlDataModel BindValueStructure<T>(string name, Func<T> get, Action<RmlValueStructure<T>> configure,
        Action<T>? replace = null) where T : struct
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(configure);
        var source = RmlValueStructure<T>.Source.FromAccessors(get, replace);
        return BindStructure(name, source, schema => RmlValueStructure<T>.Configure(schema, configure, replace is not null));
    }

    /// <summary>Binds a root RML array of value-type structures.</summary>
    /// <typeparam name="T">The structure's managed value type.</typeparam>
    /// <param name="name">Root RML array name.</param>
    /// <param name="items">Collection retained for the model's lifetime.</param>
    /// <param name="configure">Declares the members exposed for each item.</param>
    /// <returns>This model.</returns>
    /// <remarks>A writable member computes a whole replacement from the current item. Writes require an array or
    /// a writable <see cref="IList{T}"/>. Accessors run on the session thread and must avoid RmlUi re-entry or changing
    /// the list themselves. Writes are rejected if a callback raises a collection change, changes the item count, or
    /// leaves an unequal value at the target index. Observable collection changes are picked up automatically.
    /// Call <see cref="DirtyVariable"/>
    /// after external changes to other lists.</remarks>
    public RmlDataModel BindValueStructures<T>(string name, IReadOnlyList<T> items,
        Action<RmlValueStructure<T>> configure) where T : struct
    {
        Guard();
        RmlUi.Name(name);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(configure);
        AttachProperty(RmlProperty.FromValueStructures(name, "", () => items, configure, _context, _registry));
        return this;
    }
}
