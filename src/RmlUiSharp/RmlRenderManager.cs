using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Opaque identity of a native render manager within its session.</summary>
/// <remarks>Equality identifies the same manager. An identity can be retained as a historical value after the manager is released.</remarks>
public readonly record struct RmlRenderManagerIdentity
{
    private readonly object _session;
    private readonly long _id;

    internal RmlRenderManagerIdentity(object session, long id) => (_session, _id) = (session, id);
}

public sealed partial class RmlUi
{
    internal object RenderManagerSessionIdentity { get; } = new();
}

/// <summary>Identifies the native render manager and resource cache used by a context.</summary>
/// <remarks>Operations use the originating context on its session thread. Contexts sharing a renderer can share one manager.
/// A new context can obtain another reference even after the original context is disposed.</remarks>
public sealed partial class RmlRenderManager
{
    private readonly RmlContext _context;
    private readonly long _id;

    internal RmlRenderManager(RmlContext context, long id) => (_context, _id) = (context, id);

    internal RmlContext Context => _context;

    /// <summary>Gets the backend configured for the context.</summary>
    public IRmlRenderBackend? Renderer => _context.Renderer;

    /// <summary>Gets the identity shared by context and decorator references to this native manager.</summary>
    public RmlRenderManagerIdentity Identity => new(_context.Ui.RenderManagerSessionIdentity, _id);

    /// <summary>Gets whether the originating context or its session has been disposed.</summary>
    public bool IsDisposed => _context.IsDisposed;

    /// <summary>Checks whether two references identify the same native render manager in the same session.</summary>
    /// <param name="other">Another render manager reference.</param>
    /// <returns>Whether both references identify the same manager. Historical identity comparisons remain available after disposal.</returns>
    public bool SharesResourcesWith(RmlRenderManager? other) =>
        other is not null && Identity == other.Identity;

    /// <summary>Reads the native render manager's viewport in pixels.</summary>
    /// <remarks>Contexts sharing this manager also share its viewport. Creating or resizing a context
    /// updates the manager when the context's dimensions change. Rendering a context prepares the
    /// viewport with that context's dimensions. Read <see cref="RmlContext.Dimensions"/> for a specific
    /// context's own size. Use this method on the session thread while the originating context is open.</remarks>
    public (int Width, int Height) GetViewport()
    {
        _context.Guard();
        _context.Ui.Check(Native.ManagerViewport(_context.Name, _id, out int width, out int height));
        return (width, height);
    }

    /// <summary>Resolves a texture source in this manager's file texture cache.</summary>
    /// <param name="source">File name or renderer source identifier and its declaration path.</param>
    /// <returns>A view of the cached resource. The renderer loads the texture when dimensions or pixels are needed.</returns>
    public RmlTextureView GetTexture(RmlTextureSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ResolveTexture(source, readDimensions: false);
        return new(this, source);
    }

    internal long GetTextureDrawingIdentity(RmlUi ui)
    {
        // The render context has already checked the active callback and thread.
        ObjectDisposedException.ThrowIf(_context.IsDisposed, this);
        if (!ReferenceEquals(ui, _context.Ui))
            throw new ArgumentException("The file texture belongs to another RmlUi session.");
        return _id;
    }

    internal (int Width, int Height) ResolveTexture(RmlTextureSource source, bool readDimensions)
    {
        _context.Guard();
        _context.Ui.Check(Native.ManagerTexture(_context.Name, _id, source.Source, source.DefinitionSource, readDimensions,
            out int width, out int height));
        return (width, height);
    }

    internal bool SharesFileTextureWith(RmlRenderManager other, RmlTextureSource source, RmlTextureSource otherSource)
    {
        _context.Guard();
        other._context.Guard();
        if (!SharesResourcesWith(other)) return false;
        return _context.Ui.Check(Native.ManagerTexturesEqual(_context.Name, _id, source.Source, source.DefinitionSource,
            otherSource.Source, otherSource.DefinitionSource)) != 0;
    }
}

/// <summary>Describes a file texture or renderer source relative to its declaration.</summary>
/// <remarks>This declaration can be reused across sessions and renderers. Each manager caches its own resolved texture.
/// A source starting with a question mark is passed directly to the renderer.</remarks>
public sealed class RmlTextureSource
{
    /// <summary>Creates a texture declaration.</summary>
    /// <param name="source">Texture path or renderer source identifier.</param>
    /// <param name="definitionSource">URL of the document or stylesheet that declared the texture. An empty path uses the session's default resolution.</param>
    public RmlTextureSource(string source, string definitionSource = "")
    {
        Source = RmlUi.Name(source);
        DefinitionSource = RmlUi.Text(definitionSource);
    }

    /// <summary>Gets the source spelling supplied at construction.</summary>
    public string Source { get; }
    /// <summary>Gets the document or stylesheet URL used to resolve relative paths.</summary>
    public string DefinitionSource { get; }

    /// <summary>Resolves this source on the specified render manager.</summary>
    /// <param name="manager">Manager whose renderer loads and owns the texture.</param>
    /// <returns>A view of the native file texture.</returns>
    public RmlTextureView GetTexture(RmlRenderManager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        return manager.GetTexture(this);
    }
}

/// <summary>A nonowning view of a file texture in a render manager's cache.</summary>
/// <remarks>The originating context and its session must remain open. Renderer textures can be released and loaded again while the view remains usable.</remarks>
public sealed class RmlTextureView
{
    private readonly byte[] _sourceUtf8;
    private readonly byte[] _definitionUtf8;

    internal RmlTextureView(RmlRenderManager manager, RmlTextureSource source)
    {
        Manager = manager;
        Source = source;
        _sourceUtf8 = RmlElementGeometry.EncodeSource(source.Source);
        _definitionUtf8 = RmlElementGeometry.EncodeSource(source.DefinitionSource);
    }

    internal ReadOnlySpan<byte> SourceUtf8 => _sourceUtf8;
    internal ReadOnlySpan<byte> DefinitionUtf8 => _definitionUtf8;

    /// <summary>Gets the manager that owns the cached resource.</summary>
    public RmlRenderManager Manager { get; }
    /// <summary>Gets the texture declaration used to resolve this view.</summary>
    public RmlTextureSource Source { get; }

    /// <summary>Reads the native pixel dimensions, loading the texture on the renderer if needed.</summary>
    /// <returns>The renderer's dimensions. An unavailable texture typically returns zero width and height.</returns>
    public (int Width, int Height) GetDimensions() => Manager.ResolveTexture(Source, readDimensions: true);

    /// <summary>Checks whether both views refer to the same entry in the native file texture cache.</summary>
    /// <param name="other">A view whose originating context is also open.</param>
    /// <remarks>Use on the session thread. The comparison does not request a texture upload. Evicting a
    /// renderer texture leaves its cache entry intact. The result identifies the entry independently
    /// of the uploaded handle or pixel data.</remarks>
    public bool SharesTextureWith(RmlTextureView other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Manager.SharesFileTextureWith(other.Manager, Source, other.Source);
    }
}

public sealed partial class RmlContext
{
    /// <summary>Gets a reference to the native manager used for this context's renderer.</summary>
    /// <returns>A session-scoped reference valid for operations while this context is open.</returns>
    public RmlRenderManager GetRenderManager()
    {
        Guard();
        return new(this, Ui.Check(Native.RenderManagerIdentity(Name, 0)));
    }
}

public sealed partial class RmlElement
{
    /// <summary>Gets a reference to the element's native render manager, or null while detached.</summary>
    /// <returns>The render manager of the element's current context, when attached.</returns>
    public RmlRenderManager? GetRenderManager()
    {
        var context = _document.Context;
        var id = Ui.Check(Native.RenderManagerIdentity(context.Name, Id));
        return id == 0 ? null : new(context, id);
    }
}
