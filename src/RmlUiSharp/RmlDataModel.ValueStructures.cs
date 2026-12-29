namespace RmlUiSharp;

/// <summary>Defines scalar members of a value-type structure bound to an RML model.</summary>
/// <typeparam name="T">The value type stored by the application.</typeparam>
/// <remarks>Each write computes a replacement from the current structure value.
/// Configure the schema in <see cref="RmlDataModel.BindValueStructure{T}"/> or
/// <see cref="RmlDataModel.BindValueStructures{T}"/>.</remarks>
public sealed class RmlValueStructure<T> where T : struct
{
    private RmlStructure<Source>? _schema;
    private readonly bool _canReplace;

    internal RmlValueStructure(RmlStructure<Source> schema, bool canReplace) =>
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
        Schema.MemberScalarWithWriteResult(name, source => get(source.Get()), Setter(update));
        return this;
    }

    private RmlStructure<Source> Schema =>
        _schema ?? throw new InvalidOperationException("The value structure schema is already configured.");

    private Func<Source, Func<TValue, bool>?>? Setter<TValue>(Func<T, TValue, T>? update)
    {
        if (update is null) return null;
        if (!_canReplace) throw new ArgumentException("A writable member requires a structure replacement callback.", nameof(update));
        return source => source.BeginUpdate() is { } write ? value => write(current => update(current, value)) : null;
    }

    internal void Complete() => _schema = null;

    internal sealed record Source(Func<T> Get, Func<ReplaceTreeValue<T>?> BeginUpdate);
}

public sealed partial class RmlDataModel
{
    /// <summary>Binds a value-type structure as a root RML variable.</summary>
    /// <typeparam name="T">The structure's managed value type.</typeparam>
    /// <param name="name">Root RML variable name.</param>
    /// <param name="get">Obtains the current structure value.</param>
    /// <param name="configure">Declares the scalar members exposed to RML.</param>
    /// <param name="replace">Stores the whole updated structure value. Required for writable members.</param>
    /// <returns>This model.</returns>
    /// <remarks>Getters and replacement callbacks run on the session thread and must avoid RmlUi re-entry.
    /// Call <see cref="DirtyVariable"/> after making changes outside the binding.</remarks>
    public RmlDataModel BindValueStructure<T>(string name, Func<T> get, Action<RmlValueStructure<T>> configure,
        Action<T>? replace = null) where T : struct
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(configure);
        bool Update(Func<T, T> update)
        {
            replace!(update(get()));
            return true;
        }

        var source = new RmlValueStructure<T>.Source(get, () => replace is null ? null : Update);
        return BindStructure(name, source, schema => ConfigureValueSchema(schema, configure, replace is not null));
    }

    /// <summary>Binds a root RML array of value-type structures with scalar members.</summary>
    /// <typeparam name="T">The structure's managed value type.</typeparam>
    /// <param name="name">Root RML array name.</param>
    /// <param name="items">Collection retained for the model's lifetime.</param>
    /// <param name="configure">Declares the scalar members exposed for each item.</param>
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
        AttachProperty(RmlProperty.FromValueStructures(name, items,
            schema => ConfigureValueSchema(schema, configure, canReplace: true), _context));
        return this;
    }

    private static void ConfigureValueSchema<T>(RmlStructure<RmlValueStructure<T>.Source> schema,
        Action<RmlValueStructure<T>> configure, bool canReplace) where T : struct
    {
        var valueSchema = new RmlValueStructure<T>(schema, canReplace);
        try { configure(valueSchema); }
        finally { valueSchema.Complete(); }
    }
}
