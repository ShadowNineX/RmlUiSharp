using System.Runtime.InteropServices;
using RmlUiSharp.Interop;
using unsafe LookupDecoratorResource = delegate* unmanaged[Cdecl]<nint, byte*, nuint, int, RmlUiSharp.RmlDecoratorInstantiationContext.ResourceData*, int>;

namespace RmlUiSharp;

/// <summary>Creates a decorator with access to its parsed properties and active stylesheet resources.</summary>
/// <param name="context">A resource lookup borrowed for the duration of this callback.</param>
/// <returns>The decorator, or null to reject the declaration.</returns>
public delegate IRmlCustomDecorator? RmlDecoratorFactory(scoped RmlDecoratorInstantiationContext context);

/// <summary>A resource reference that can be used by the decorator instance that looked it up.</summary>
public sealed class RmlDecoratorTexture
{
    internal RmlDecoratorTexture(object owner, nuint index, int width, int height) =>
        (Owner, Index, Width, Height) = (owner, index, width, height);

    internal object Owner { get; }
    internal nuint Index { get; }

    /// <summary>Gets the texture width in pixels on the renderer that created the decorator.</summary>
    public int Width { get; }

    /// <summary>Gets the texture height in pixels on the renderer that created the decorator.</summary>
    public int Height { get; }
}

/// <summary>A sprite's owned metadata and its renderer-managed atlas texture.</summary>
/// <param name="Sprite">The rectangle, display scale and source metadata from the active stylesheet.</param>
/// <param name="Texture">The atlas resource. Normalize the sprite rectangle by its size on the current renderer to obtain UV coordinates.</param>
public sealed record RmlDecoratorSprite(RmlSprite Sprite, RmlDecoratorTexture Texture);

/// <summary>Provides access to parsed properties and resources while RmlUi is instancing a decorator.</summary>
/// <remarks>Retain the returned texture or sprite instead of this callback context. Each texture may only be submitted by the
/// decorator instance created by this callback. It is loaded on the renderer that draws an element.</remarks>
public readonly unsafe ref struct RmlDecoratorInstantiationContext // sonda-ignore: cs/unsafe-code
{
    // The resource view and its sprite strings are borrowed from the native callback.
    [StructLayout(LayoutKind.Sequential)]
    internal struct ResourceData
    {
        internal nuint Index;
        internal int Width, Height;
        internal byte* SheetName, ImageSource, DefinitionSource;
        internal int DefinitionLine;
        internal float DisplayScale, X, Y, SpriteWidth, SpriteHeight;
    }

    private readonly IReadOnlyDictionary<string, RmlStyleProperty>? _properties;
    private readonly nint _resources;
    private readonly LookupDecoratorResource _lookup;

    internal RmlDecoratorInstantiationContext(IReadOnlyDictionary<string, RmlStyleProperty> properties,
        nint resources, LookupDecoratorResource lookup)
    {
        _properties = properties;
        TextureOwner = new object();
        _resources = resources;
        _lookup = lookup;
    }

    internal object TextureOwner { get; }

    /// <summary>Gets the decorator's parsed local RCSS properties as owned snapshots.</summary>
    public IReadOnlyDictionary<string, RmlStyleProperty> Properties => _properties ??
        throw new InvalidOperationException("The decorator properties are available only during instancing.");

    /// <summary>Loads a texture using the source of the decorator property for relative path resolution.</summary>
    /// <param name="source">Resource path as understood by the active RmlUi system interface and renderer.</param>
    /// <returns>The texture, or null if RmlUi does not have a source for the declaration or cannot load it.</returns>
    public RmlDecoratorTexture? GetTexture(string source) => TryLookup(source, false, out var data) ? CreateTexture(data) : null;

    /// <summary>Looks up a sprite from the active stylesheet and loads its atlas relative to the spritesheet declaration.</summary>
    /// <param name="name">Sprite name in an active <c>@spritesheet</c>.</param>
    /// <returns>The sprite and its texture, or null if the sprite or its texture is unavailable.</returns>
    public RmlDecoratorSprite? GetSprite(string name)
    {
        if (!TryLookup(name, true, out var data)) return null;
        var sprite = new RmlSprite(Marshal.PtrToStringUTF8((nint)data.SheetName)!, Marshal.PtrToStringUTF8((nint)data.ImageSource)!,
            Marshal.PtrToStringUTF8((nint)data.DefinitionSource)!, data.DefinitionLine, data.DisplayScale,
            new(data.X, data.Y, data.SpriteWidth, data.SpriteHeight));
        return new(sprite, CreateTexture(data));
    }

    private RmlDecoratorTexture CreateTexture(ResourceData data) => new(TextureOwner, data.Index, data.Width, data.Height);

    private bool TryLookup(string name, bool sprite, out ResourceData data)
    {
        if (_resources == 0) throw new InvalidOperationException("Decorator resources are available only during resource-aware instancing.");
        RmlUi.Name(name);
        var encoded = RmlElementGeometry.EncodeSource(name);
        ResourceData result = default;
        int status;
        fixed (byte* pointer = encoded)
            status = _lookup(_resources, pointer, (nuint)encoded.Length, sprite ? 1 : 0, &result);
        if (status < 0) throw new RmlException("RmlUi could not query the decorator resource.");
        data = result;
        return status == 1;
    }
}
