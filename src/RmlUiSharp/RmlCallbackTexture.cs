using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Creates a texture handle using the native render manager's information for this invocation.</summary>
/// <param name="context">The generating manager's identity, viewport and renderer.</param>
/// <returns>A fresh handle with positive dimensions, or a zero handle to retry later.</returns>
public delegate RmlTexture RmlCallbackTextureContextFactory(scoped RmlCallbackTextureContext context);

/// <summary>Read-only information about the render manager generating a callback texture.</summary>
/// <remarks>The factory can use the renderer directly. The usual restrictions on re-entering RmlUi apply.</remarks>
public readonly ref struct RmlCallbackTextureContext
{
    internal RmlCallbackTextureContext(IRmlRenderBackend renderer, RmlRenderManagerIdentity managerIdentity,
        (int Width, int Height) viewport) => (Renderer, ManagerIdentity, Viewport) = (renderer, managerIdentity, viewport);

    /// <summary>Gets the backend that owns the generated handle.</summary>
    public IRmlRenderBackend Renderer { get; }

    /// <summary>Gets the native render manager's session-scoped identity.</summary>
    public RmlRenderManagerIdentity ManagerIdentity { get; }

    /// <summary>Gets the native manager's viewport in pixels at the time of generation.</summary>
    public (int Width, int Height) Viewport { get; }
}

public sealed partial class RmlRenderManager
{
    internal (RmlCallbackTexture Texture, long ManagerId) PrepareLayerCapture(RmlUi ui)
    {
        // Already inside the synchronous render callback, so avoid re-entering the session guard.
        ObjectDisposedException.ThrowIf(_context.IsDisposed, this);
        if (!ReferenceEquals(ui, _context.Ui))
            throw new ArgumentException("The capture render manager belongs to another RmlUi session.", nameof(ui));
        return (new(this, _context, _id, 0), _id);
    }

    /// <summary>Creates a native callback texture from copied premultiplied RGBA8 pixels.</summary>
    /// <param name="pixels">Tightly packed pixels in row order. The caller can reuse this buffer after the call.</param>
    /// <param name="width">Positive pixel width.</param>
    /// <param name="height">Positive pixel height.</param>
    /// <returns>A unique texture that uploads when first read.</returns>
    public RmlCallbackTexture MakeCallbackTexture(ReadOnlySpan<byte> pixels, int width, int height) =>
        new(this, _context, MakeCallbackTextureResource(pixels, width, height), ownsResource: true);

    // The pixel span is pinned for the synchronous native copy only.
    internal unsafe RmlCallbackTexture.Resource MakeCallbackTextureResource(ReadOnlySpan<byte> pixels, int width, int height) // sonda-ignore: cs/unsafe-code
    {
        _context.Guard();
        RmlCallbackTexture.ValidatePixels(pixels, width, height);

        fixed (byte* pointer = pixels)
        {
            long texture = _context.Ui.Check(Native.MakePixelCallbackTexture(_context.Name, _id, pointer,
                (nuint)pixels.Length, width, height));
            return new(_id, texture);
        }
    }

    /// <summary>Creates a native callback texture that adopts a handle from this render manager's backend.</summary>
    /// <param name="createTexture">Returns a fresh handle from the supplied renderer with positive dimensions, or a zero handle to retry later.</param>
    /// <returns>A unique lazy texture. The native resource owns each valid handle the factory returns.</returns>
    /// <remarks>The factory runs on the session thread and can use the renderer directly. It cannot re-enter RmlUi.
    /// Return a fresh handle after the renderer releases the previous one. If a nonzero handle has invalid dimensions,
    /// RmlUi releases it and reports the validation error.</remarks>
    public RmlCallbackTexture MakeCallbackTexture(Func<IRmlRenderBackend, RmlTexture> createTexture) =>
        new(this, _context, MakeCallbackTextureResource(createTexture), ownsResource: true);

    /// <summary>Creates a lazy callback texture with access to the generating native manager's information.</summary>
    /// <param name="createTexture">Returns a fresh renderer handle with positive dimensions, or zero to retry later.</param>
    /// <returns>A unique lazy texture that owns each valid handle the factory returns.</returns>
    public RmlCallbackTexture MakeCallbackTextureWithContext(RmlCallbackTextureContextFactory createTexture) =>
        new(this, _context, MakeCallbackTextureResourceWithContext(createTexture), ownsResource: true);

    internal RmlCallbackTexture.Resource MakeCallbackTextureResource(Func<IRmlRenderBackend, RmlTexture> createTexture)
    {
        _context.Guard();
        ArgumentNullException.ThrowIfNull(createTexture);
        return MakeFactoryTexture(createTexture, null);
    }

    internal RmlCallbackTexture.Resource MakeCallbackTextureResourceWithContext(RmlCallbackTextureContextFactory createTexture)
    {
        _context.Guard();
        ArgumentNullException.ThrowIfNull(createTexture);
        return MakeFactoryTexture(null, createTexture);
    }

    // The GC handle's ownership moves to native only when accepted is set.
    private unsafe RmlCallbackTexture.Resource MakeFactoryTexture(Func<IRmlRenderBackend, RmlTexture>? createTexture, // sonda-ignore: cs/unsafe-code
        RmlCallbackTextureContextFactory? createWithContext)
    {
        var renderer = Renderer ?? throw new InvalidOperationException("The render manager has no backend.");
        var ui = _context.Ui;
        var rendererId = ui.GetRegisteredCallbackTextureRendererId(renderer);
        var state = new GCHandle<CallbackTextureFactory>(new(ui, renderer, Identity, createTexture, createWithContext));
        int accepted = 0;
        try
        {
            nint userData = GCHandle<CallbackTextureFactory>.ToIntPtr(state);
            long result = createWithContext is null
                ? Native.MakeFactoryCallbackTexture(_context.Name, _id, rendererId, userData,
                    &GenerateCallbackTexture, &DropCallbackTexture, out accepted)
                : Native.MakeContextCallbackTexture(_context.Name, _id, rendererId, userData,
                    &GenerateCallbackTextureWithContext, &DropCallbackTexture, out accepted);
            return new(_id, ui.Check(result));
        }
        finally
        {
            if (accepted == 0) state.Dispose();
        }
    }

    private sealed record CallbackTextureFactory(RmlUi Ui, IRmlRenderBackend Renderer, RmlRenderManagerIdentity ManagerIdentity,
        Func<IRmlRenderBackend, RmlTexture>? CreateTexture, RmlCallbackTextureContextFactory? CreateWithContext);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nuint GenerateCallbackTexture(nint state, int* width, int* height) => // sonda-ignore: cs/unsafe-code
        GenerateFactoryTexture(state, default, width, height);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nuint GenerateCallbackTextureWithContext(nint state, int viewportWidth, int viewportHeight, // sonda-ignore: cs/unsafe-code
        int* width, int* height) => GenerateFactoryTexture(state, (viewportWidth, viewportHeight), width, height);

    // The output pointers belong to the native callback and are used synchronously.
    private static unsafe nuint GenerateFactoryTexture(nint state, (int Width, int Height) viewport, int* width, int* height) // sonda-ignore: cs/unsafe-code
    {
        var factory = GCHandle<CallbackTextureFactory>.FromIntPtr(state).Target!;
        using var scope = factory.Ui.EnterCallback();
        try
        {
            var texture = factory.CreateWithContext is { } contextual
                ? contextual(new(factory.Renderer, factory.ManagerIdentity, viewport))
                : factory.CreateTexture!(factory.Renderer);
            if (texture.Handle == 0) return 0;
            *width = texture.Width;
            *height = texture.Height;
            // Return the rejected handle so that native can release it on the same backend.
            if (texture.Width <= 0 || texture.Height <= 0)
                factory.Ui.Capture(new RmlException("A transferred callback texture needs positive dimensions."));
            return texture.Handle;
        }
        catch (Exception error)
        {
            factory.Ui.Capture(error);
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void DropCallbackTexture(nint state) => GCHandle<CallbackTextureFactory>.FromIntPtr(state).Dispose();
}

public sealed partial class RmlUi
{
    internal int GetRegisteredCallbackTextureRendererId(IRmlRenderBackend renderer) => MatchRenderer(renderer);
}

/// <summary>References a lazy callback texture in one native render manager.</summary>
/// <remarks>Use on the session thread. Closing the originating context invalidates dimensions queries and drawing.
/// Dispose releases a directly created resource or closes a view borrowed from a callback texture source.
/// Retiring the native render manager or shutting down the session releases its resources.</remarks>
public sealed class RmlCallbackTexture : IDisposable
{
    private readonly RmlContext _context;
    private readonly Resource _resource;
    private readonly bool _ownsResource;
    private bool _disposed;

    internal RmlCallbackTexture(RmlRenderManager manager, RmlContext context, long managerId, long texture)
        : this(manager, context, new Resource(managerId, texture), ownsResource: true) { }

    internal RmlCallbackTexture(RmlRenderManager manager, RmlContext context, Resource resource, bool ownsResource) =>
        (Manager, _context, _resource, _ownsResource) = (manager, context, resource, ownsResource);

    internal void CompleteLayerCapture(long textureId) => _resource.TextureId = textureId;

    /// <summary>Gets the render manager that owns this texture.</summary>
    public RmlRenderManager Manager { get; }

    /// <summary>Gets whether this wrapper has been disposed or its originating context is closed.</summary>
    public bool IsDisposed => _disposed || _resource.TextureId == 0 || _context.IsDisposed;

    internal (long ManagerId, long TextureId) GetDrawingIdentity(RmlUi ui)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (!ReferenceEquals(ui, _context.Ui))
            throw new ArgumentException("The callback texture belongs to another RmlUi session.");
        return (_resource.ManagerId, _resource.TextureId);
    }

    /// <summary>Gets the native pixel dimensions, generating the texture on the renderer if needed.</summary>
    /// <returns>Zero width and height if the renderer produced no handle. A later call can retry generation.</returns>
    /// <remarks><see cref="RmlUi.ReleaseTextures"/> can release the upload without closing this resource.
    /// A captured layer cannot be regenerated after eviction and reports zero dimensions.</remarks>
    public (int Width, int Height) GetDimensions()
    {
        ObjectDisposedException.ThrowIf(_disposed || _resource.TextureId == 0, this);
        _context.Guard();
        _context.Ui.Check(Native.CallbackTextureDimensions(_context.Name, _resource.ManagerId, _resource.TextureId,
            out int width, out int height));
        return (width, height);
    }

    /// <summary>Closes this reference. An owning reference also releases the native resource and any uploaded handle.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        if (_ownsResource)
            _resource.Release(_context.Ui);
        _disposed = true;
    }

    internal static void ValidatePixels(ReadOnlySpan<byte> pixels, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (pixels.Length % 4 != 0 || (long)width * height != pixels.Length / 4)
            throw new ArgumentException("The buffer must contain exactly four bytes per pixel.", nameof(pixels));
    }

    internal sealed class Resource(long managerId, long textureId)
    {
        internal long ManagerId { get; } = managerId;
        internal long TextureId { get; set; } = textureId;

        internal void Release(RmlUi ui)
        {
            if (TextureId == 0) return;
            if (!ui.IsDisposed)
            {
                ui.Guard();
                long result = Native.ReleaseCallbackTexture(ManagerId, TextureId);
                TextureId = 0;
                ui.Check(result);
            }
            else TextureId = 0;
        }
    }
}
