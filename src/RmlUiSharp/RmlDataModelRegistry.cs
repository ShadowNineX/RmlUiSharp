using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Shares native data model definitions and transforms between selected models in one RmlUi session.</summary>
/// <remarks>Create models with <see cref="RmlContext.CreateDataModelWithRegistry"/> to use this registry.
/// Register types through one of those models. Transforms can be registered or invoked directly. The registry lasts until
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

    /// <summary>Registers a transform for every model that uses this registry, including future models.</summary>
    /// <param name="name">A unique transform name.</param>
    /// <param name="transform">A synchronous transform that receives and returns supported variants.</param>
    /// <returns>This registry.</returns>
    /// <remarks>No context or model is required. The callback must avoid RmlUi re-entry.</remarks>
    public RmlDataModelRegistry RegisterTransform(string name, RmlDataTransform transform)
    {
        Ui.Guard();
        ArgumentNullException.ThrowIfNull(transform);
        RegisterTransformCore(null, RmlUi.Utf8Name(name), transform);
        return this;
    }

    internal void RegisterTransform(long modelId, string name, RmlDataTransform transform) =>
        RegisterTransformCore(modelId, name, transform);

    private void RegisterTransformCore(long? modelId, string name, RmlDataTransform transform)
    {
        // TransformFuncRegister::Register returns void and cannot replace a registered function.
        if (name is "round" or "format" or "to_lower" or "to_upper" || _transformTokens.ContainsKey(name))
            throw new ArgumentException($"A transform named '{name}' is already registered.", nameof(name));
        var token = Ui.NextFunctionToken();
        _transformTokens.Add(name, token);
        bool registered = false;
        try
        {
            Ui.Transforms.Add(token, transform);
            var status = modelId is long model
                ? Native.ModelRegisterTransform(model, name, token)
                : Native.RegistryRegisterTransform(Id, name, token);
            registered = status >= 0;
            Ui.Check(status);
        }
        finally
        {
            if (!registered)
            {
                Ui.Transforms.Remove(token);
                _transformTokens.Remove(name);
            }
        }
    }

    /// <summary>Invokes a native transform in this registry without creating a context or model.</summary>
    /// <param name="name">The transform name, including native built-ins such as <c>round</c>.</param>
    /// <param name="arguments">Supported variants in the order accepted by the transform.</param>
    /// <param name="result">An owned result, including null for an empty variant.</param>
    /// <returns>False for a missing transform. An existing transform may return an empty variant.</returns>
    public bool TryInvokeTransform(string name, ReadOnlySpan<object?> arguments, out object? result)
    {
        Ui.Guard();
        return TryInvokeTransform(null, name, arguments, out result);
    }

    internal bool TryInvokeTransform(long? modelId, string name, ReadOnlySpan<object?> arguments, out object? result)
    {
        name = RmlUi.Utf8Name(name);
        var transfer = new TransformTransfer(arguments.ToArray());
        using var handle = new GCHandle<TransformTransfer>(transfer);
        var source = (nuint)GCHandle<TransformTransfer>.ToIntPtr(handle);
        var status = modelId is long model
            ? Native.ModelInvokeTransform(model, name, source, Callbacks.ReadTransformArgumentsCallback, Callbacks.WriteTransformResultCallback)
            : Native.RegistryInvokeTransform(Id, name, source, Callbacks.ReadTransformArgumentsCallback, Callbacks.WriteTransformResultCallback);
        bool found = Ui.Check(status) != 0;
        result = transfer.Result;
        return found;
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
