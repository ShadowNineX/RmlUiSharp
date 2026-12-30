using System.Numerics;
using System.Runtime.InteropServices;
using unsafe SetDecoratorElementData = delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nuint, void>, int>;
using RmlUiSharp.Interop;
using unsafe ReadDecoratorTextureSize = delegate* unmanaged[Cdecl]<nint, nuint, int*, int*, int>;
using unsafe SubmitDecoratorMesh = delegate* unmanaged[Cdecl]<nint, RmlUiSharp.RmlVertex*, nuint, int*, nuint, byte*, nuint, int>;
using unsafe SubmitTexturedDecoratorMesh = delegate* unmanaged[Cdecl]<nint, RmlUiSharp.RmlVertex*, nuint, int*, nuint, nuint, int>;

namespace RmlUiSharp;

/// <summary>Defines one local RCSS property of a custom decorator.</summary>
/// <param name="Name">Local RCSS property name.</param>
/// <param name="DefaultValue">Value accepted by one of the registered parsers.</param>
/// <param name="Parser">Name of the first registered parser to try.</param>
/// <param name="Parameters">Comma-separated arguments for the first parser.</param>
public sealed record RmlDecoratorProperty(string Name, string DefaultValue, string Parser, string Parameters = "")
{
    /// <summary>Additional registered parsers, tried in order after the first parser rejects a value.</summary>
    public IReadOnlyList<RmlStyleParserBinding> FallbackParsers { get; init; } = [];
}

/// <summary>A managed decorator instantiated from parsed RCSS properties.</summary>
/// <remarks>One decorator may serve multiple elements. Geometry is generated on native layout invalidation,
/// retained by the native renderer and released automatically. Callbacks must not re-enter RmlUi.</remarks>
public interface IRmlCustomDecorator
{
    /// <summary>Generates the retained triangles for a decorated element's paint box.</summary>
    void GenerateGeometry(RmlDecoratorGeometryContext context);
    /// <summary>Called when the native stylesheet no longer retains this decorator instance.</summary>
    void OnRelease() { }
}

/// <summary>Temporary writer for a decorator's native retained geometry.</summary>
// The native drawing writer is borrowed only during geometry generation.
public readonly unsafe ref struct RmlDecoratorGeometryContext // sonda-ignore: cs/unsafe-code
{
    private readonly nint _writer;
    private readonly SubmitDecoratorMesh _add;
    private readonly SetDecoratorElementData _setElementData;
    private readonly object? _textureOwner;
    private readonly SubmitTexturedDecoratorMesh _addTexture;
    private readonly ReadDecoratorTextureSize _textureSize;

    internal RmlDecoratorGeometryContext(RmlBoxArea area, Vector2 size, float opacity, nint writer, SubmitDecoratorMesh add,
        SetDecoratorElementData setElementData, object? textureOwner = null, SubmitTexturedDecoratorMesh addTexture = null, ReadDecoratorTextureSize textureSize = null)
    {
        Area = area;
        Size = size;
        Opacity = opacity;
        _writer = writer;
        _add = add;
        _setElementData = setElementData;
        _textureOwner = textureOwner;
        _addTexture = addTexture;
        _textureSize = textureSize;
    }
    /// <summary>Native paint area selected by the decorator declaration.</summary>
    public RmlBoxArea Area { get; }
    /// <summary>Rounded paint-box dimensions in pixels.</summary>
    public Vector2 Size { get; }
    /// <summary>Computed opacity for the element. Apply this to premultiplied vertex colors as appropriate.</summary>
    public float Opacity { get; }
    /// <summary>Attaches a managed object to this generated paint box.</summary>
    /// <param name="data">The object exposed by <see cref="RmlDecoratorRenderContext.ElementData"/> when rendering this paint box.</param>
    /// <param name="onRelease">An optional synchronous callback for the attached object when native RmlUi retires it.</param>
    /// <remarks>Call once per generation. After this method returns successfully, the release callback runs exactly once,
    /// including if generation later fails. It must not re-enter RmlUi. A paint box can retain data without adding a mesh.</remarks>
    public void SetElementData(object data, Action<object>? onRelease = null)
    {
        RequireWriter();
        ArgumentNullException.ThrowIfNull(data);
        var handle = GCHandle.Alloc(new DecoratorElementData(data, onRelease));
        if (_setElementData(_writer, (nuint)GCHandle.ToIntPtr(handle), &Callbacks.ReleaseDecoratorElementData) == 0)
        {
            handle.Free();
            throw new InvalidOperationException("This decorator paint box already has element data.");
        }
    }

    /// <summary>Adds retained indexed triangles in paint-box coordinates, optionally with a document-relative texture.</summary>
    /// <remarks>Geometry is copied synchronously. The renderer applies native transforms and clipping on each render.
    /// Vertices use premultiplied colors. Rounded corners require corresponding geometry.</remarks>
    public void AddMesh(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, string? textureSource = null)
    {
        RequireWriter();
        RmlElementGeometry.Validate(vertices, indices);
        ReadOnlySpan<byte> source = RmlElementGeometry.EncodeSource(textureSource);
        fixed (RmlVertex* v = vertices)
        fixed (int* i = indices)
        fixed (byte* s = source)
            if (_add(_writer, v, (nuint)vertices.Length, i, (nuint)indices.Length, s, (nuint)source.Length) == 0)
                throw new RmlException("RmlUi rejected the custom decorator geometry or its texture.");
    }

    /// <summary>Adds retained triangles textured with a resource looked up by this decorator instance.</summary>
    /// <param name="vertices">Paint-box positions, premultiplied colors, and normalized texture coordinates.</param>
    /// <param name="indices">Three vertex indices per triangle.</param>
    /// <param name="texture">Texture returned by the factory callback that created this decorator.</param>
    /// <exception cref="ArgumentException"><paramref name="texture"/> belongs to a different decorator instance.</exception>
    /// <exception cref="RmlException">The current renderer could not supply the texture or retain the mesh.</exception>
    public void AddMeshWithTexture(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, RmlDecoratorTexture texture)
    {
        RequireTexture(texture);
        RmlElementGeometry.Validate(vertices, indices);
        int result;
        fixed (RmlVertex* v = vertices)
        fixed (int* i = indices)
            result = _addTexture(_writer, v, (nuint)vertices.Length, i, (nuint)indices.Length, texture.Index);
        if (result == 0) throw new RmlException("RmlUi rejected the custom decorator geometry or its texture.");
    }

    /// <summary>Gets the texture's dimensions in pixels on the renderer that will draw this retained mesh.</summary>
    /// <param name="texture">Texture returned by the factory callback that created this decorator.</param>
    /// <returns>The current renderer's texture dimensions, which can differ from the factory's lookup.</returns>
    /// <exception cref="ArgumentException"><paramref name="texture"/> belongs to a different decorator instance.</exception>
    /// <exception cref="RmlException">The texture could not be loaded on the current renderer.</exception>
    public Vector2 GetTextureSize(RmlDecoratorTexture texture)
    {
        RequireTexture(texture);
        int width, height;
        if (_textureSize(_writer, texture.Index, &width, &height) == 0)
            throw new RmlException("RmlUi could not load the decorator texture on the current renderer.");
        return new(width, height);
    }

    private void RequireTexture(RmlDecoratorTexture texture)
    {
        RequireWriter();
        ArgumentNullException.ThrowIfNull(texture);
        if (!ReferenceEquals(_textureOwner, texture.Owner))
            throw new ArgumentException("The texture belongs to a different decorator instance.", nameof(texture));
    }

    private void RequireWriter()
    {
        if (_writer == 0) throw new InvalidOperationException("The geometry context is available only during decorator geometry generation.");
    }
}

public sealed partial class RmlUi
{
    internal readonly record struct CustomDecoratorInstance(IRmlCustomDecorator Decorator, object Owner);

    private readonly Dictionary<long, RmlDecoratorFactory> _decoratorFactories = [];
    private readonly Dictionary<string, (long Token, bool WithResources)> _decoratorRegistrations = new(StringComparer.Ordinal);
    private readonly Dictionary<long, CustomDecoratorInstance> _customDecorators = [];
    private long _nextDecoratorFactory, _nextCustomDecorator;

    /// <summary>Registers a custom decorator with a native RCSS property schema and an ordered shorthand.</summary>
    /// <remarks>Register before loading sheets using the effect. Each property has an ordered chain of registered native or managed parsers.
    /// The shorthand uses the declared property order. Registration lasts until session shutdown.</remarks>
    public RmlUi RegisterDecoratorInstancer(string name, IReadOnlyList<RmlDecoratorProperty> properties,
        Func<IReadOnlyDictionary<string, RmlStyleProperty>, IRmlCustomDecorator?> factory,
        RmlShorthandType shorthand = RmlShorthandType.FallThrough)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return RegisterDecoratorInstancerCore(name, properties, context => factory(context.Properties), shorthand, false);
    }

    /// <summary>Registers a custom decorator that can look up textures and sprites from its active stylesheet.</summary>
    /// <param name="name">The custom RCSS decorator name.</param>
    /// <param name="properties">The local schema in shorthand order.</param>
    /// <param name="factory">The callback invoked by RmlUi with parsed properties and a temporary resource lookup.</param>
    /// <param name="shorthand">How the RCSS shorthand distributes its arguments.</param>
    /// <returns>This session.</returns>
    /// <remarks>Retained resources are loaded on the renderer for each painted element. Use the geometry context to query
    /// dimensions if different renderers can load different sizes for the same source.</remarks>
    public RmlUi RegisterDecoratorInstancerWithResources(string name, IReadOnlyList<RmlDecoratorProperty> properties,
        RmlDecoratorFactory factory, RmlShorthandType shorthand = RmlShorthandType.FallThrough) =>
        RegisterDecoratorInstancerCore(name, properties, factory, shorthand, true);

    /// <summary>Replaces the factory used for future instances of a registered managed decorator.</summary>
    /// <param name="name">The registered custom RCSS decorator name.</param>
    /// <param name="factory">Creates a decorator from properties parsed by the existing registration.</param>
    /// <returns>This session.</returns>
    /// <remarks>The registration keeps its property definitions and shorthand. Existing decorator instances and
    /// stylesheet cache entries remain usable. Use a fresh stylesheet to instantiate an identical cached
    /// declaration with the replacement.</remarks>
    /// <exception cref="RmlException">The name has no managed decorator registration.</exception>
    public RmlUi ReplaceDecoratorInstancer(string name, Func<IReadOnlyDictionary<string, RmlStyleProperty>, IRmlCustomDecorator?> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return ReplaceDecoratorInstancerCore(name, context => factory(context.Properties), false);
    }

    /// <summary>Replaces the resource-aware factory used for future instances of a registered managed decorator.</summary>
    /// <param name="name">The name originally registered with <see cref="RegisterDecoratorInstancerWithResources"/>.</param>
    /// <param name="factory">Creates a decorator using the existing schema and the active stylesheet's resources.</param>
    /// <returns>This session.</returns>
    /// <remarks>Existing decorator instances, their resources and stylesheet cache entries keep their native lifetimes.</remarks>
    /// <exception cref="RmlException">The name has no resource-aware managed decorator registration.</exception>
    public RmlUi ReplaceDecoratorInstancerWithResources(string name, RmlDecoratorFactory factory) =>
        ReplaceDecoratorInstancerCore(name, factory, true);

    private RmlUi ReplaceDecoratorInstancerCore(string name, RmlDecoratorFactory factory, bool requireResources)
    {
        Guard();
        RequireStyleName(name);
        ArgumentNullException.ThrowIfNull(factory);
        if (!_decoratorRegistrations.TryGetValue(name, out var registration))
            throw new RmlException("The decorator has no managed instancer registration.");
        if (requireResources && !registration.WithResources)
            throw new RmlException("The decorator must have been registered with resource access.");
        _decoratorFactories[registration.Token] = factory;
        return this;
    }

    private RmlUi RegisterDecoratorInstancerCore(string name, IReadOnlyList<RmlDecoratorProperty> properties,
        RmlDecoratorFactory factory, RmlShorthandType shorthand, bool withResources)
    {
        Guard();
        RequireStyleName(name);
        ArgumentNullException.ThrowIfNull(properties);
        ArgumentNullException.ThrowIfNull(factory);
        if (properties.Count is < 1 or > 127) throw new ArgumentOutOfRangeException(nameof(properties));
        var schema = properties.Select(ToEffectProperty).ToArray();
        Guard();
        var token = checked(++_nextDecoratorFactory);
        _decoratorFactories.Add(token, factory);
        bool reservedName = false;
        bool registered = false;
        try
        {
            RegisterEffectSchema("decorator", schema, shorthand, (ptr, count) =>
            {
                reservedName = _decoratorRegistrations.TryAdd(name, (token, withResources));
                if (!reservedName)
                    throw new RmlException("Decorator instancer name is already registered or invalid.");
                var result = withResources
                    ? Native.RegisterDecoratorInstancerWithResources(name, token, ptr, count, shorthand,
                        Callbacks.DecoratorCreateWithResourcesCallback, Callbacks.DecoratorReleaseCallback, Callbacks.DecoratorGenerateWithResourcesCallback,
                        Callbacks.DecoratorRenderCallback)
                    : Native.RegisterDecoratorInstancer(name, token, ptr, count, shorthand,
                        Callbacks.DecoratorCreateCallback, Callbacks.DecoratorReleaseCallback, Callbacks.DecoratorGenerateCallback,
                        Callbacks.DecoratorRenderCallback);
                // A managed callback error can be surfaced after the native factory commits.
                registered = result >= 0;
                Check(result);
            });
        }
        catch when (!registered)
        {
            if (reservedName) _decoratorRegistrations.Remove(name);
            _decoratorFactories.Remove(token);
            throw;
        }
        return this;
    }

    private static RmlEffectProperty ToEffectProperty(RmlDecoratorProperty property)
    {
        ArgumentNullException.ThrowIfNull(property);
        return new(property.Name, property.DefaultValue, property.Parser, property.Parameters) { FallbackParsers = property.FallbackParsers };
    }

    // Both resource-aware and legacy instancers store their callback result under a native lifetime token.
    internal long CreateCustomDecorator(long factory, scoped RmlDecoratorInstantiationContext context)
    {
        uint initialFailure = CallbackFailureVersion;
        var decorator = _decoratorFactories[factory](context);
        if (decorator is null) return 0;
        if (initialFailure != CallbackFailureVersion)
        {
            decorator.OnRelease();
            return 0;
        }
        var token = checked(++_nextCustomDecorator);
        _customDecorators.Add(token, new(decorator, context.TextureOwner));
        return token;
    }
    internal CustomDecoratorInstance GetCustomDecorator(long token) => _customDecorators[token];
    internal void ReleaseCustomDecorator(long token)
    {
        if (_customDecorators.Remove(token, out var instance)) instance.Decorator.OnRelease();
    }
}
