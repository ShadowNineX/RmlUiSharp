using System.Runtime.InteropServices;
using RmlUiSharp.Interop;
using unsafe LookupDecoratorResource = delegate* unmanaged[Cdecl]<nint, byte*, nuint, RmlUiSharp.Interop.DecoratorResourceKind, RmlUiSharp.RmlDecoratorInstantiationContext.ResourceData*, int>;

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

/// <summary>Scoped access to the native manager used to instantiate a decorator.</summary>
/// <remarks>Use the view during the factory callback. The native manager owns file resources loaded through this view.</remarks>
// The native operations and lookup pointer are borrowed for this callback only.
public readonly unsafe ref struct RmlDecoratorRenderManager // sonda-ignore: cs/unsafe-code
{
    private readonly object _sessionIdentity;
    private readonly nint _resources;
    private readonly DecoratorManagerOperations* _operations;

    internal RmlDecoratorRenderManager(object sessionIdentity, nint resources, DecoratorManagerOperations* operations)
    {
        _sessionIdentity = sessionIdentity;
        _resources = resources;
        _operations = operations;
    }

    /// <summary>Gets an opaque value comparable to the identity of a context's render manager.</summary>
    public RmlRenderManagerIdentity Identity
    {
        get
        {
            Guard();
            long id = _operations->Identity(_resources);
            if (id == 0) throw new RmlException("RmlUi could not identify the decorator's render manager.");
            return new(_sessionIdentity, id);
        }
    }

    /// <summary>Resolves an explicit file source in this manager's cache and reads its pixel dimensions.</summary>
    /// <param name="source">Texture source and its definition path. Use the instantiation context's texture lookup for the decorator declaration path.</param>
    /// <returns>Native pixel dimensions. An unavailable texture typically has zero width and height.</returns>
    public (int Width, int Height) GetTextureDimensions(RmlTextureSource source)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(source);
        var image = RmlElementGeometry.EncodeSource(source.Source);
        var definition = RmlElementGeometry.EncodeSource(source.DefinitionSource);
        int width, height;
        fixed (byte* imageData = image)
        fixed (byte* definitionData = definition)
            if (_operations->TextureDimensions(_resources, imageData, (nuint)image.Length,
                definitionData, (nuint)definition.Length, &width, &height) == 0)
                throw new RmlException("RmlUi could not query the decorator's render manager texture.");
        return (width, height);
    }

    private void Guard()
    {
        if (_resources == 0 || _operations == null)
            throw new InvalidOperationException("The render manager is available only during decorator instancing.");
    }
}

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
    private readonly object _sessionIdentity;
    private readonly nint _resources;
    private readonly LookupDecoratorResource _lookup;
    private readonly DecoratorManagerOperations* _managerOperations;

    internal RmlDecoratorInstantiationContext(IReadOnlyDictionary<string, RmlStyleProperty> properties,
        object sessionIdentity, nint resources, LookupDecoratorResource lookup, DecoratorManagerOperations* managerOperations)
    {
        _properties = properties;
        TextureOwner = new object();
        _sessionIdentity = sessionIdentity;
        _resources = resources;
        _lookup = lookup;
        _managerOperations = managerOperations;
    }

    internal object TextureOwner { get; }

    /// <summary>Gets the decorator's parsed local RCSS properties as owned snapshots.</summary>
    public IReadOnlyDictionary<string, RmlStyleProperty> Properties => _properties ??
        throw new InvalidOperationException("The decorator properties are available only during instancing.");

    /// <summary>Gets a temporary view of the native manager used by the decorator factory.</summary>
    /// <returns>The instancing manager and its texture cache. A reused decorator can later draw through a different manager.</returns>
    public RmlDecoratorRenderManager GetRenderManager()
    {
        if (_resources == 0 || _managerOperations == null)
            throw new InvalidOperationException("The render manager is available only during resource-aware decorator instancing.");
        return new(_sessionIdentity, _resources, _managerOperations);
    }

    /// <summary>Loads a texture using the source of the decorator property for relative path resolution.</summary>
    /// <param name="source">Resource path as understood by the active RmlUi system interface and renderer.</param>
    /// <returns>The texture, or null if RmlUi does not have a source for the declaration or cannot load it.</returns>
    public RmlDecoratorTexture? GetTexture(string source) =>
        TryLookup(source, DecoratorResourceKind.Texture, out var data) ? CreateTexture(data) : null;

    /// <summary>Looks up a sprite from the active stylesheet and loads its atlas relative to the spritesheet declaration.</summary>
    /// <param name="name">Sprite name in an active <c>@spritesheet</c>.</param>
    /// <returns>The sprite and its texture, or null if the sprite or its texture is unavailable.</returns>
    public RmlDecoratorSprite? GetSprite(string name) => TryLookup(name, DecoratorResourceKind.Sprite, out var data)
        ? new(CreateSprite(data), CreateTexture(data)) : null;

    /// <summary>Copies a sprite's metadata from the active stylesheet without loading its atlas.</summary>
    /// <param name="name">Sprite name in an active <c>@spritesheet</c>.</param>
    /// <returns>Owned sprite metadata, or null if the sprite is not declared.</returns>
    public RmlSprite? GetSpriteMetadata(string name) =>
        TryLookup(name, DecoratorResourceKind.SpriteMetadata, out var data) ? CreateSprite(data) : null;

    private static RmlSprite CreateSprite(ResourceData data) =>
        new(Marshal.PtrToStringUTF8((nint)data.SheetName)!, Marshal.PtrToStringUTF8((nint)data.ImageSource)!,
            Marshal.PtrToStringUTF8((nint)data.DefinitionSource)!, data.DefinitionLine, data.DisplayScale,
            new(data.X, data.Y, data.SpriteWidth, data.SpriteHeight));

    private RmlDecoratorTexture CreateTexture(ResourceData data) => new(TextureOwner, data.Index, data.Width, data.Height);

    private bool TryLookup(string name, DecoratorResourceKind kind, out ResourceData data)
    {
        if (_resources == 0) throw new InvalidOperationException("Decorator resources are available only during resource-aware instancing.");
        RmlUi.Name(name);
        var encoded = RmlElementGeometry.EncodeSource(name);
        ResourceData result = default;
        int status;
        fixed (byte* pointer = encoded)
            status = _lookup(_resources, pointer, (nuint)encoded.Length, kind, &result);
        if (status < 0) throw new RmlException("RmlUi could not query the decorator resource.");
        data = result;
        return status == 1;
    }
}
