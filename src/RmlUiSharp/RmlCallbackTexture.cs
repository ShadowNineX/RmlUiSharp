using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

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
    // The pixel span is pinned for the synchronous native copy only.
    public unsafe RmlCallbackTexture MakeCallbackTexture(ReadOnlySpan<byte> pixels, int width, int height) // sonda-ignore: cs/unsafe-code
    {
        _context.Guard();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (pixels.Length % 4 != 0 || (long)width * height != pixels.Length / 4)
            throw new ArgumentException("The buffer must contain exactly four bytes per pixel.", nameof(pixels));

        fixed (byte* pointer = pixels)
        {
            long texture = _context.Ui.Check(Native.MakePixelCallbackTexture(_context.Name, _id, pointer,
                (nuint)pixels.Length, width, height));
            return new(this, _context, _id, texture);
        }
    }

    /// <summary>Creates a native callback texture that adopts a handle from this render manager's backend.</summary>
    /// <param name="createTexture">Returns a fresh handle from the supplied renderer with positive dimensions, or a zero handle to retry later.</param>
    /// <returns>A unique lazy texture. The native resource owns each valid handle the factory returns.</returns>
    /// <remarks>The factory runs on the session thread and can use the renderer directly. It cannot re-enter RmlUi.
    /// Return a fresh handle after the renderer releases the previous one. If a nonzero handle has invalid dimensions,
    /// RmlUi releases it and reports the validation error.</remarks>
    // These callbacks hold a regular GC handle. Native ownership begins only when accepted is set.
    public unsafe RmlCallbackTexture MakeCallbackTexture(Func<IRmlRenderBackend, RmlTexture> createTexture) // sonda-ignore: cs/unsafe-code
    {
        _context.Guard();
        ArgumentNullException.ThrowIfNull(createTexture);
        var renderer = Renderer ?? throw new InvalidOperationException("The render manager has no backend.");
        var ui = _context.Ui;
        var rendererId = ui.GetRegisteredCallbackTextureRendererId(renderer);
        var state = new GCHandle<CallbackTextureFactory>(new(ui, renderer, createTexture));
        int accepted = 0;
        try
        {
            long texture = ui.Check(Native.MakeFactoryCallbackTexture(_context.Name, _id, rendererId,
                GCHandle<CallbackTextureFactory>.ToIntPtr(state), &GenerateCallbackTexture, &DropCallbackTexture, out accepted));
            return new(this, _context, _id, texture);
        }
        finally
        {
            if (accepted == 0) state.Dispose();
        }
    }

    private sealed record CallbackTextureFactory(RmlUi Ui, IRmlRenderBackend Renderer, Func<IRmlRenderBackend, RmlTexture> CreateTexture);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    // The output pointers belong to the native callback and are used synchronously.
    private static unsafe nuint GenerateCallbackTexture(nint state, int* width, int* height) // sonda-ignore: cs/unsafe-code
    {
        var factory = GCHandle<CallbackTextureFactory>.FromIntPtr(state).Target!;
        using var scope = factory.Ui.EnterCallback();
        try
        {
            var texture = factory.CreateTexture(factory.Renderer);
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

/// <summary>Owns a lazy callback texture in one native render manager.</summary>
/// <remarks>Use on the session thread. Closing the originating context invalidates dimensions queries and drawing.
/// Dispose releases the resource early. Retiring the native render manager or shutting down the session also releases it.</remarks>
public sealed class RmlCallbackTexture : IDisposable
{
    private readonly RmlContext _context;
    private readonly long _manager;
    private long _texture;

    internal RmlCallbackTexture(RmlRenderManager manager, RmlContext context, long managerId, long texture) =>
        (Manager, _context, _manager, _texture) = (manager, context, managerId, texture);

    internal void CompleteLayerCapture(long textureId) => _texture = textureId;

    /// <summary>Gets the render manager that owns this texture.</summary>
    public RmlRenderManager Manager { get; }

    /// <summary>Gets whether this wrapper has been disposed or its originating context is closed.</summary>
    public bool IsDisposed => _texture == 0 || _context.IsDisposed;

    internal (long ManagerId, long TextureId) GetDrawingIdentity(RmlUi ui)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (!ReferenceEquals(ui, _context.Ui))
            throw new ArgumentException("The callback texture belongs to another RmlUi session.");
        return (_manager, _texture);
    }

    /// <summary>Gets the native pixel dimensions, generating the texture on the renderer if needed.</summary>
    /// <returns>Zero width and height if the renderer produced no handle. A later call can retry generation.</returns>
    /// <remarks><see cref="RmlUi.ReleaseTextures"/> can release the upload without closing this resource.
    /// A captured layer cannot be regenerated after eviction and reports zero dimensions.</remarks>
    public (int Width, int Height) GetDimensions()
    {
        ObjectDisposedException.ThrowIf(_texture == 0, this);
        _context.Guard();
        _context.Ui.Check(Native.CallbackTextureDimensions(_context.Name, _manager, _texture, out int width, out int height));
        return (width, height);
    }

    /// <summary>Releases the native callback resource and its renderer handle, if it has uploaded.</summary>
    public void Dispose()
    {
        if (_texture == 0) return;
        var ui = _context.Ui;
        if (!ui.IsDisposed)
        {
            ui.Guard();
            long result = Native.ReleaseCallbackTexture(_manager, _texture);
            _texture = 0;
            ui.Check(result);
        }
        else _texture = 0;
    }
}
