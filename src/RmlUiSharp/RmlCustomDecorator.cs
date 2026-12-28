using System.Numerics;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Defines one local RCSS property of a custom decorator.</summary>
public sealed record RmlDecoratorProperty(string Name, string DefaultValue, string Parser, string Parameters = "");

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
    private readonly delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, byte*, nuint, int> _add;

    internal RmlDecoratorGeometryContext(RmlBoxArea area, Vector2 size, float opacity, nint writer,
        delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, byte*, nuint, int> add)
    {
        Area = area;
        Size = size;
        Opacity = opacity;
        _writer = writer;
        _add = add;
    }
    /// <summary>Native paint area selected by the decorator declaration.</summary>
    public RmlBoxArea Area { get; }
    /// <summary>Rounded paint-box dimensions in pixels.</summary>
    public Vector2 Size { get; }
    /// <summary>Computed opacity for the element. Apply this to premultiplied vertex colors as appropriate.</summary>
    public float Opacity { get; }
    /// <summary>Adds retained indexed triangles in paint-box coordinates, optionally with a document-relative texture.</summary>
    /// <remarks>Geometry is copied synchronously. The renderer applies native transforms and clipping on each render.
    /// Vertices use premultiplied colors. Rounded corners require corresponding geometry.</remarks>
    public void AddMesh(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, string? textureSource = null)
    {
        if (_writer == 0) throw new InvalidOperationException("The geometry context is available only during decorator geometry generation.");
        RmlElementGeometry.Validate(vertices, indices);
        ReadOnlySpan<byte> source = RmlElementGeometry.EncodeSource(textureSource);
        fixed (RmlVertex* v = vertices)
        fixed (int* i = indices)
        fixed (byte* s = source)
            if (_add(_writer, v, (nuint)vertices.Length, i, (nuint)indices.Length, s, (nuint)source.Length) == 0)
                throw new RmlException("RmlUi rejected the custom decorator geometry or its texture.");
    }
}

public sealed partial class RmlUi
{
    private readonly Dictionary<long, Func<IReadOnlyDictionary<string, RmlStyleProperty>, IRmlCustomDecorator?>> _decoratorFactories = [];
    private readonly Dictionary<long, IRmlCustomDecorator> _customDecorators = [];
    private long _nextDecoratorFactory, _nextCustomDecorator;

    /// <summary>Registers a custom decorator with a native RCSS property schema and an ordered shorthand.</summary>
    /// <remarks>Register before loading sheets using the effect. Each property uses a registered native or managed parser.
    /// The shorthand uses the declared property order. Registration lasts until session shutdown.</remarks>
    public RmlUi RegisterDecoratorInstancer(string name, IReadOnlyList<RmlDecoratorProperty> properties,
        Func<IReadOnlyDictionary<string, RmlStyleProperty>, IRmlCustomDecorator?> factory,
        RmlShorthandType shorthand = RmlShorthandType.FallThrough)
    {
        Guard();
        RequireStyleName(name);
        ArgumentNullException.ThrowIfNull(properties);
        ArgumentNullException.ThrowIfNull(factory);
        if (properties.Count is < 1 or > 127) throw new ArgumentOutOfRangeException(nameof(properties));
        var schema = properties.Select(p =>
        {
            ArgumentNullException.ThrowIfNull(p);
            return new RmlEffectProperty(p.Name, p.DefaultValue, p.Parser, p.Parameters);
        }).ToArray();
        var token = checked(++_nextDecoratorFactory);
        _decoratorFactories.Add(token, factory);
        try
        {
            RegisterEffectSchema("decorator", schema, shorthand, (ptr, count) =>
                Check(Native.RegisterDecoratorInstancer(name, token, ptr, count, shorthand,
                    Callbacks.DecoratorCreateCallback, Callbacks.DecoratorReleaseCallback, Callbacks.DecoratorGenerateCallback)));
        }
        catch
        {
            _decoratorFactories.Remove(token);
            throw;
        }
        return this;
    }

    internal long CreateCustomDecorator(long factory, IReadOnlyDictionary<string, RmlStyleProperty> properties)
    {
        var decorator = _decoratorFactories[factory](properties);
        if (decorator is null) return 0;
        var token = checked(++_nextCustomDecorator);
        _customDecorators.Add(token, decorator);
        return token;
    }
    internal IRmlCustomDecorator GetCustomDecorator(long token) => _customDecorators[token];
    internal void ReleaseCustomDecorator(long token)
    {
        if (_customDecorators.Remove(token, out var decorator)) decorator.OnRelease();
    }
}
