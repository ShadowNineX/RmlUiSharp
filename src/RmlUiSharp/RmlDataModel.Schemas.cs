namespace RmlUiSharp;

public sealed partial class RmlContext
{
    private readonly Dictionary<Type, Delegate> _dataStructures = [];

    /// <summary>Registers a reusable typed structure schema for data models in this context.</summary>
    /// <remarks>Schema delegates are evaluated when a model binds a structure, not during registration.
    /// Native RmlUi variable definitions remain owned by each bound model, and may reference other registered schemas.</remarks>
    public RmlContext RegisterDataStructure<T>(Action<RmlStructure<T>> configure) where T : class =>
        RegisterDataStructure(typeof(T), configure);

    /// <summary>Registers a reusable value-type structure schema for data models in this context.</summary>
    /// <remarks>The schema runs when a model binds a structure. Each binding supplies its own accessors.</remarks>
    public RmlContext RegisterDataValueStructure<T>(Action<RmlValueStructure<T>> configure) where T : struct =>
        RegisterDataStructure(typeof(T), configure);

    private RmlContext RegisterDataStructure(Type type, Delegate configure)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(configure);
        if (!_dataStructures.TryAdd(type, configure))
            throw new InvalidOperationException($"A data structure for {type.Name} is already registered in this context.");
        return this;
    }

    /// <summary>Returns whether a reusable structure schema has been registered for this type in the context.</summary>
    public bool HasDataStructure<T>() where T : class =>
        HasDataStructure(typeof(T));

    /// <summary>Returns whether a reusable value-type structure schema is registered in this context.</summary>
    public bool HasDataValueStructure<T>() where T : struct =>
        HasDataStructure(typeof(T));

    private bool HasDataStructure(Type type)
    {
        Guard();
        return _dataStructures.ContainsKey(type);
    }

    /// <summary>Removes a registered schema from future bindings. Existing model definitions remain valid.</summary>
    public bool UnregisterDataStructure<T>() where T : class =>
        UnregisterDataStructure(typeof(T));

    /// <summary>Removes a registered value-type structure schema from future bindings. Existing model definitions remain valid.</summary>
    public bool UnregisterDataValueStructure<T>() where T : struct =>
        UnregisterDataStructure(typeof(T));

    private bool UnregisterDataStructure(Type type)
    {
        Guard();
        return _dataStructures.Remove(type);
    }

    internal Action<TSchema> GetDataStructure<TSchema>(Type type)
    {
        Guard();
        if (_dataStructures.TryGetValue(type, out var schema)) return (Action<TSchema>)schema;
        throw new InvalidOperationException($"No data structure for {type.Name} is registered in this context.");
    }
}

public sealed partial class RmlDataModel
{
    /// <summary>Binds a reference object using its registered context-wide structure schema.</summary>
    public RmlDataModel BindStructure<T>(string name, T source) where T : class =>
        BindStructure(name, source, static schema => schema.UseRegisteredSchema());

    /// <summary>Binds a reference-object collection using its registered context-wide item schema.</summary>
    public RmlDataModel BindStructures<T>(string name, IReadOnlyList<T> items) where T : class =>
        BindStructures(name, items, static schema => schema.UseRegisteredSchema());

    /// <summary>Binds a read-only value using its registered context-wide structure schema.</summary>
    public RmlDataModel BindValueStructure<T>(string name, Func<T> get) where T : struct =>
        BindValueStructure(name, get, static schema => schema.UseRegisteredSchema());

    /// <summary>Binds a collection of values using its registered context-wide item schema.</summary>
    /// <remarks>Writable members require an array or a writable <see cref="IList{T}"/>.</remarks>
    public RmlDataModel BindValueStructures<T>(string name, IReadOnlyList<T> items) where T : struct =>
        BindValueStructures(name, items, static schema => schema.UseRegisteredSchema());
}
