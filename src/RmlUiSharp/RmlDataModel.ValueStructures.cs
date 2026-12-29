namespace RmlUiSharp;

/// <summary>Defines scalar members of a value-type structure bound to an RML model.</summary>
/// <typeparam name="T">The value type stored by the application.</typeparam>
/// <remarks>Each write computes a replacement from the current structure value.
/// Configure the schema in <see cref="RmlDataModel.BindValueStructure{T}"/>.</remarks>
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
        Schema.Member(name, source => get(source.Get()), Setter(update));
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
        Schema.MemberScalar(name, source => get(source.Get()), Setter(update));
        return this;
    }

    private RmlStructure<Source> Schema =>
        _schema ?? throw new InvalidOperationException("The value structure schema is already configured.");

    private Action<Source, TValue>? Setter<TValue>(Func<T, TValue, T>? update)
    {
        if (update is null) return null;
        if (!_canReplace) throw new ArgumentException("A writable member requires a structure replacement callback.", nameof(update));
        return (source, value) => source.Replace!(update(source.Get(), value));
    }

    internal void Complete() => _schema = null;

    internal sealed record Source(Func<T> Get, Action<T>? Replace);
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
        var source = new RmlValueStructure<T>.Source(get, replace);
        return BindStructure(name, source, schema =>
        {
            var valueSchema = new RmlValueStructure<T>(schema, replace is not null);
            try { configure(valueSchema); }
            finally { valueSchema.Complete(); }
        });
    }
}
