using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Shares native data model definitions and transforms between selected models in one RmlUi session.</summary>
/// <remarks>Create models with <see cref="RmlContext.CreateDataModelWithRegistry"/> to use this registry.
/// Register types and transforms through one of those models before consuming them. The registry lasts until
/// the session is disposed, even after the registering model and its context are gone.</remarks>
public sealed class RmlDataModelRegistry
{
    private readonly Dictionary<string, long> _transformTokens = new(StringComparer.Ordinal);
    internal RmlUi Ui { get; }
    internal long Id { get; }
    internal Dictionary<Type, object> ScalarDefinitions { get; } = [];

    internal RmlDataModelRegistry(RmlUi ui, long id) => (Ui, Id) = (ui, id);

    /// <summary>Gets an owned snapshot of the custom scalar definition for this type, or null when it is absent.</summary>
    public RmlDataScalarDefinition? GetRegisteredScalarDefinition<T>()
    {
        Ui.Guard();
        return ScalarDefinitions.GetValueOrDefault(typeof(T)) is RegisteredScalar<T> definition
            ? new(typeof(T), definition.Representation, definition.Decode is not null)
            : null;
    }

    internal void RegisterTransform(long modelId, string name, RmlDataTransform transform)
    {
        // TransformFuncRegister::Register returns void and cannot replace a registered function.
        if (name is "round" or "format" or "to_lower" or "to_upper" || _transformTokens.ContainsKey(name))
            throw new ArgumentException($"A transform named '{name}' is already registered.", nameof(name));
        var token = Ui.NextFunctionToken();
        Ui.Check(Native.ModelRegisterTransform(modelId, name, token));
        Ui.Transforms.Add(token, transform);
        _transformTokens.Add(name, token);
    }

    internal void Detach()
    {
        ScalarDefinitions.Clear();
        foreach (var token in _transformTokens.Values) Ui.Transforms.Remove(token);
        _transformTokens.Clear();
    }
}

public sealed partial class RmlUi
{
    private readonly List<RmlDataModelRegistry> _dataModelRegistries = [];

    /// <summary>Creates a session-owned native data model registry that can be shared across contexts.</summary>
    public RmlDataModelRegistry CreateDataModelRegistry()
    {
        Guard();
        var registry = new RmlDataModelRegistry(this, NextFunctionToken());
        _dataModelRegistries.Add(registry);
        try { Check(Native.RegisterDataModelRegistry(registry.Id)); }
        catch { _dataModelRegistries.Remove(registry); throw; }
        return registry;
    }
}
