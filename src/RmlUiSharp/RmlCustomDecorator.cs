using System.Numerics;
using System.Runtime.InteropServices;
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
public readonly unsafe ref struct RmlDecoratorGeometryContext
{
    private readonly RmlElementRenderContext _writer;
    internal RmlDecoratorGeometryContext(RmlBoxArea area, Vector2 size, float opacity, nint writer,
        delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, byte*, nuint, int> add)
    {
        Area = area;
        Opacity = opacity;
        _writer = new(size, writer, add);
    }
    /// <summary>Native paint area selected by the decorator declaration.</summary>
    public RmlBoxArea Area { get; }
    /// <summary>Rounded paint-box dimensions in pixels.</summary>
    public Vector2 Size => _writer.Size;
    /// <summary>Computed opacity for the element. Apply this to premultiplied vertex colors as appropriate.</summary>
    public float Opacity { get; }
    /// <summary>Adds retained indexed triangles in paint-box coordinates, optionally with a document-relative texture.</summary>
    /// <remarks>Geometry is copied synchronously. The renderer applies native transforms and clipping on each render.
    /// Vertices use premultiplied colors. Rounded corners require corresponding geometry.</remarks>
    public void AddMesh(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, string? textureSource = null) =>
        _writer.Draw(vertices, indices, textureSource);
}

public sealed partial class RmlUi
{
    private readonly Dictionary<long, Func<IReadOnlyDictionary<string, RmlStyleProperty>, IRmlCustomDecorator?>> _decoratorFactories = [];
    private readonly Dictionary<long, IRmlCustomDecorator> _customDecorators = [];
    private long _nextDecoratorFactory, _nextCustomDecorator;

    /// <summary>Registers a custom decorator with a native RCSS property schema and an ordered shorthand.</summary>
    /// <remarks>Register before loading sheets using the effect. Each property uses a registered native or managed parser.
    /// The shorthand uses the declared property order. Registration lasts until session shutdown.</remarks>
    public unsafe RmlUi RegisterDecoratorInstancer(string name, IReadOnlyList<RmlDecoratorProperty> properties,
        Func<IReadOnlyDictionary<string, RmlStyleProperty>, IRmlCustomDecorator?> factory,
        RmlShorthandType shorthand = RmlShorthandType.FallThrough)
    {
        Guard();
        RequireStyleName(name);
        ArgumentNullException.ThrowIfNull(properties);
        ArgumentNullException.ThrowIfNull(factory);
        if (properties.Count is < 1 or > 127) throw new ArgumentOutOfRangeException(nameof(properties));
        if (shorthand is not (RmlShorthandType.FallThrough or RmlShorthandType.Replicate))
            throw new ArgumentOutOfRangeException(nameof(shorthand));
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in properties)
        {
            ArgumentNullException.ThrowIfNull(property);
            RequireStyleName(property.Name);
            if (property.Name == "decorator" || !names.Add(property.Name))
                throw new ArgumentException("Duplicate or reserved decorator property name.", nameof(properties));
            Text(property.DefaultValue);
            Name(property.Parser);
            Text(property.Parameters);
        }
        var allocations = new List<nint>(properties.Count * 4);
        var schema = new Native.EffectPropertyDescriptor[properties.Count];
        nint Copy(string value)
        {
            var ptr = Marshal.StringToCoTaskMemUTF8(value);
            allocations.Add(ptr);
            return ptr;
        }
        var token = checked(++_nextDecoratorFactory);
        _decoratorFactories.Add(token, factory);
        try
        {
            for (var i = 0; i < schema.Length; i++)
            {
                var p = properties[i];
                schema[i] = new(Copy(p.Name), Copy(p.DefaultValue), Copy(p.Parser), Copy(p.Parameters));
            }
            fixed (Native.EffectPropertyDescriptor* ptr = schema)
                Check(Native.RegisterDecoratorInstancer(name, token, (nuint)ptr, (nuint)schema.Length, shorthand,
                    Callbacks.DecoratorCreateCallback, Callbacks.DecoratorReleaseCallback, Callbacks.DecoratorGenerateCallback));
        }
        catch
        {
            _decoratorFactories.Remove(token);
            throw;
        }
        finally
        {
            foreach (var ptr in allocations) Marshal.FreeCoTaskMem(ptr);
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
