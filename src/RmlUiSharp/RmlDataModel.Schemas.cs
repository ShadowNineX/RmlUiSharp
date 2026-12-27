namespace RmlUiSharp;

public sealed partial class RmlContext
{
    private readonly Dictionary<Type, Delegate> _dataStructures = [];

    /// <summary>Registers a reusable typed structure schema for data models in this context.</summary>
    /// <remarks>Schema delegates are evaluated when a model binds a structure, not during registration.
    /// Native RmlUi variable definitions remain owned by each bound model, and may reference other registered schemas.</remarks>
    public RmlContext RegisterDataStructure<T>(Action<RmlStructure<T>> configure) where T : class
    {
        Guard();
        ArgumentNullException.ThrowIfNull(configure);
        if (!_dataStructures.TryAdd(typeof(T), configure))
            throw new InvalidOperationException($"A data structure for {typeof(T).Name} is already registered in this context.");
        return this;
    }

    /// <summary>Returns whether a reusable structure schema has been registered for this type in the context.</summary>
    public bool HasDataStructure<T>() where T : class
    {
        Guard();
        return _dataStructures.ContainsKey(typeof(T));
    }

    /// <summary>Removes a registered schema from future bindings. Existing model definitions remain valid.</summary>
    public bool UnregisterDataStructure<T>() where T : class
    {
        Guard();
        return _dataStructures.Remove(typeof(T));
    }

    internal Action<RmlStructure<T>> GetDataStructure<T>() where T : class
    {
        Guard();
        if (_dataStructures.TryGetValue(typeof(T), out var schema)) return (Action<RmlStructure<T>>)schema;
        throw new InvalidOperationException($"No data structure for {typeof(T).Name} is registered in this context.");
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
}
