using System.Runtime.ExceptionServices;

namespace RmlUiSharp;

/// <summary>Owns a reusable declaration of a lazy callback texture, with a separate native resource per render manager.</summary>
/// <remarks>Use and dispose the source on the active session thread once it has resolved a texture.
/// The source can be reused in a later session until disposed.</remarks>
public sealed class RmlCallbackTextureSource : IDisposable
{
    private Func<RmlRenderManager, RmlCallbackTexture.Resource>? _create;
    private readonly Dictionary<RmlRenderManagerIdentity, RmlCallbackTexture.Resource> _textures = [];
    private WeakReference<RmlUi>? _session;

    /// <summary>Creates a source that transfers a fresh texture handle from the selected backend when needed.</summary>
    /// <param name="createTexture">Factory that returns a fresh handle with positive dimensions, or a zero handle to retry later.</param>
    /// <remarks>The factory runs on the session thread and can use the renderer directly. It cannot re-enter RmlUi.</remarks>
    public RmlCallbackTextureSource(Func<IRmlRenderBackend, RmlTexture> createTexture)
    {
        ArgumentNullException.ThrowIfNull(createTexture);
        _create = manager => manager.MakeCallbackTextureResource(createTexture);
    }

    private RmlCallbackTextureSource(Func<RmlRenderManager, RmlCallbackTexture.Resource> createResource) =>
        _create = createResource;

    /// <summary>Creates a shared lazy texture source whose factory can inspect each generating native manager.</summary>
    /// <param name="createTexture">Returns a fresh renderer handle with positive dimensions, or zero to retry later.</param>
    /// <returns>A source that lazily creates a separate texture per native manager.</returns>
    public static RmlCallbackTextureSource FromFactoryWithContext(RmlCallbackTextureContextFactory createTexture)
    {
        ArgumentNullException.ThrowIfNull(createTexture);
        return new((RmlRenderManager manager) => manager.MakeCallbackTextureResourceWithContext(createTexture));
    }

    /// <summary>Creates a source from tightly packed premultiplied RGBA8 pixels, copied during construction.</summary>
    /// <param name="pixels">Four bytes per pixel in row order.</param>
    /// <param name="width">Positive pixel width.</param>
    /// <param name="height">Positive pixel height.</param>
    public RmlCallbackTextureSource(ReadOnlySpan<byte> pixels, int width, int height)
    {
        RmlCallbackTexture.ValidatePixels(pixels, width, height);
        byte[] copy = pixels.ToArray();
        _create = manager => manager.MakeCallbackTextureResource(copy, width, height);
    }

    /// <summary>Gets a view of this source's callback texture for the specified render manager.</summary>
    /// <param name="manager">Manager whose renderer owns the native resource.</param>
    /// <returns>A context-bound view. The renderer generates the texture when dimensions or pixels are needed.</returns>
    /// <remarks>Disposing a view leaves the cached texture available to other views. Disposing the source invalidates all its views.</remarks>
    public RmlCallbackTexture GetTexture(RmlRenderManager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ObjectDisposedException.ThrowIf(_create is null, this);
        var context = manager.Context;
        context.Guard();

        var ui = context.Ui;
        if (_session is null || !_session.TryGetTarget(out var previousSession) || !ReferenceEquals(ui, previousSession))
        {
            // Only one native session can be active. A previous session has already released its resources.
            _textures.Clear();
            _session = new(ui);
        }

        var identity = manager.Identity;
        if (!_textures.TryGetValue(identity, out var resource))
        {
            resource = _create(manager);
            _textures.Add(identity, resource);
        }
        return new(manager, context, resource, ownsResource: false);
    }

    /// <summary>Releases all native textures that this source owns and invalidates their views.</summary>
    public void Dispose()
    {
        if (_create is null) return;
        RmlUi? ui = null;
        _session?.TryGetTarget(out ui);
        if (ui is { IsDisposed: false })
            ui.Guard();

        _create = null;
        Exception? error = null;
        if (ui is not null)
        {
            foreach (var resource in _textures.Values)
            {
                try { resource.Release(ui); }
                catch (Exception releaseError) { error ??= releaseError; }
            }
        }
        _textures.Clear();
        if (error is not null) ExceptionDispatchInfo.Throw(error);
    }
}
