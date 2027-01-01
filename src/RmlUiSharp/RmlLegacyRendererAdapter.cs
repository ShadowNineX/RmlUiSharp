using System.Numerics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp;

/// <summary>Vertex attributes used by a straight-alpha rendering host.</summary>
/// <param name="Position">Position in pixels.</param>
/// <param name="Color">Straight-alpha RGBA color.</param>
/// <param name="TexCoord">Texture coordinates.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlLegacyVertex(Vector2 Position, RmlColor Color, Vector2 TexCoord);

/// <summary>Receives straight-alpha draws and texture uploads through <see cref="RmlLegacyRendererAdapter"/>.</summary>
/// <remarks>Callbacks are synchronous on the UI thread, and spans are valid only during each callback.
/// Keep the host and its graphics device alive until the RmlUi session has released its resources.</remarks>
public interface IRmlLegacyRenderer
{
    /// <summary>Gets the texture, scissor, and transform features the host supplies.</summary>
    RmlRendererCapabilities Capabilities => RmlRendererCapabilities.None;

    /// <summary>Draws indexed triangles. A zero texture handle denotes an untextured draw.</summary>
    void Draw(ReadOnlySpan<RmlLegacyVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture);

    /// <summary>Compiles geometry for one host texture handle, or returns zero to use an immediate draw.</summary>
    /// <remarks>Each nonzero result transfers one acquisition of a compiled resource to the adapter.</remarks>
    nuint CompileGeometry(ReadOnlySpan<RmlLegacyVertex> vertices, ReadOnlySpan<int> indices, nuint texture) => 0;

    /// <summary>Draws a nonzero compiled host handle using the current renderer state.</summary>
    void DrawCompiledGeometry(nuint geometry, Vector2 translation) { }

    /// <summary>Releases a nonzero compiled host handle.</summary>
    void ReleaseCompiledGeometry(nuint geometry) { }

    /// <summary>Loads a file into a straight-alpha texture, or returns default when unavailable.</summary>
    RmlTexture LoadTexture(string source) => default;

    /// <summary>Uploads straight-alpha RGBA8 pixels, or returns zero when unavailable.</summary>
    nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height) => 0;

    /// <summary>Releases a nonzero host texture handle after its geometry variants have been released.</summary>
    void ReleaseTexture(nuint texture) { }

    /// <summary>Sets the current scissor rectangle, or disables scissoring when null.</summary>
    void SetScissor(RmlClip? region) { }

    /// <summary>Sets the current transform matrix. Identity clears the transform.</summary>
    void SetTransform(Matrix4x4 transform) { }
}

/// <summary>Adapts RmlUi's premultiplied rendering callbacks to a straight-alpha host.</summary>
/// <remarks>Register with <see cref="RmlUiBuilder.WithRenderer"/>. The adapter converts and retains a copy of each
/// compiled mesh. Host compilation is deferred until the texture is known, and a declined variant is retried
/// on the next draw. Texture factories must return handles obtained from this adapter's load or upload methods.
/// Each acquisition has its own identity, and releasing it discards its compiled variants before releasing the
/// host texture. The host can recycle that handle afterward. Supports rectangular scissoring and transforms.
/// Clip masks share the scissor with ordinary clipping. Set and Intersect replace its bounds with the
/// translated mesh rectangle. SetInverse keeps the previous bounds.
/// Host callbacks run on the session thread and cannot re-enter RmlUi or the adapter.</remarks>
public sealed class RmlLegacyRendererAdapter(IRmlLegacyRenderer host) : IRmlCompiledGeometryRenderer
{
    private sealed class AdaptedGeometry(RmlLegacyVertex[] vertices, int[] indices)
    {
        internal RmlLegacyVertex[] Vertices { get; } = vertices;
        internal int[] Indices { get; } = indices;
        internal HashSet<AdaptedTexture> Textures { get; } = [];
    }

    private sealed class AdaptedTexture(nuint hostHandle)
    {
        internal nuint HostHandle { get; } = hostHandle;
        internal Dictionary<AdaptedGeometry, nuint> Variants { get; } = [];
    }

    private static long _nextTextureId;
    private readonly IRmlLegacyRenderer _host = host ?? throw new ArgumentNullException(nameof(host));
    private readonly Dictionary<nuint, AdaptedGeometry> _geometries = [];
    private readonly Dictionary<nuint, AdaptedTexture> _textures = [];
    private readonly AdaptedTexture _untextured = new(0);
    private NativeInterface? _nativeInterface;
    private NativeInterface? _compiledNativeInterface;
    private nuint _nextGeometryId;
    private bool _normalScissorEnabled;
    private bool _effectiveScissorEnabled;
    private RmlClip? _scissorBounds;

    /// <inheritdoc />
    public RmlRendererCapabilities Capabilities =>
        _host.Capabilities & (RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform);

    /// <summary>Gets a stable backend for registration through RmlUi's native compatibility adapter.</summary>
    /// <remarks>Pass the result to <see cref="RmlUiBuilder.WithRenderer"/> or to a context as its renderer.
    /// The session owns the native adapter. It converts vertices and uploads to straight alpha and calls
    /// <see cref="IRmlLegacyRenderer.Draw"/> directly, without invoking host geometry compilation.
    /// For callback texture factories, obtain handles from this adapter's load or upload methods.
    /// Use <see cref="GetAdaptedInterface(bool)"/> to opt into host compilation with native conversion.</remarks>
    public IRmlRenderBackend GetAdaptedInterface() => GetAdaptedInterface(false);

    /// <summary>Gets the native compatibility backend for the selected geometry mode.</summary>
    /// <param name="compileGeometry">True to compile straight-alpha geometry for each texture on first use.
    /// False to draw immediately, as with <see cref="GetAdaptedInterface()"/>.</param>
    /// <remarks>Each mode has a distinct, stable backend. Contexts registered with the same backend share
    /// a render manager. A zero result from <see cref="IRmlLegacyRenderer.CompileGeometry"/> draws immediately
    /// and retries compilation on the next draw. An exception skips that draw and propagates through Render.
    /// Each compiled acquisition is released before its geometry or texture is discarded.</remarks>
    public IRmlRenderBackend GetAdaptedInterface(bool compileGeometry)
    {
        if (compileGeometry) return _compiledNativeInterface ??= new(this, true);
        return _nativeInterface ??= new(this, false);
    }

    // Keep the straight-alpha receiver private to the callback path. A caller of
    // IRmlRenderer.Draw or GenerateTexture always supplies premultiplied input.
    internal sealed class NativeInterface(RmlLegacyRendererAdapter owner, bool compileGeometry) : IRmlRenderBackend
    {
        public RmlRendererCapabilities Capabilities => owner.Capabilities;
        internal bool CompileGeometry { get; } = compileGeometry;
        internal IRmlLegacyRenderer Host => owner._host;
        internal nuint ResolveTexture(nuint texture) => owner.ResolveTexture(texture).HostHandle;
        internal IRmlRenderer Receiver { get; } = new NativeReceiver(owner);
    }

    private sealed class NativeReceiver(RmlLegacyRendererAdapter owner) : IRmlRenderer
    {
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) =>
            owner._host.Draw(MemoryMarshal.Cast<RmlVertex, RmlLegacyVertex>(vertices), indices, translation,
                owner.ResolveTexture(texture).HostHandle);

        public RmlTexture LoadTexture(string source) => owner.LoadTexture(source);
        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height) =>
            owner.UploadStraight(pixels, width, height);
        public void ReleaseTexture(nuint texture) => owner.ReleaseTexture(texture);
        public void SetScissor(RmlClip? region) => owner._host.SetScissor(region);
        public void SetTransform(Matrix4x4 transform) => owner.SetTransform(transform);
    }

    /// <inheritdoc />
    public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) =>
        _host.Draw(ConvertVertices(vertices), indices, translation, ResolveTexture(texture).HostHandle);

    /// <inheritdoc />
    public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
    {
        nuint id = checked(++_nextGeometryId);
        _geometries.Add(id, new(ConvertVertices(vertices), indices.ToArray()));
        return id;
    }

    /// <inheritdoc />
    public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture)
    {
        var mesh = _geometries[geometry];
        var image = ResolveTexture(texture);
        if (!image.Variants.TryGetValue(mesh, out nuint variant))
        {
            image.Variants.EnsureCapacity(image.Variants.Count + 1);
            mesh.Textures.EnsureCapacity(mesh.Textures.Count + 1);
            variant = _host.CompileGeometry(mesh.Vertices, mesh.Indices, image.HostHandle);
            if (variant == 0)
            {
                _host.Draw(mesh.Vertices, mesh.Indices, translation, image.HostHandle);
                return;
            }
            image.Variants.Add(mesh, variant);
            mesh.Textures.Add(image);
        }
        _host.DrawCompiledGeometry(variant, translation);
    }

    /// <inheritdoc />
    public void ReleaseGeometry(nuint geometry)
    {
        if (!_geometries.Remove(geometry, out var mesh)) return;
        ExceptionDispatchInfo? failure = null;
        foreach (var image in mesh.Textures)
            if (image.Variants.Remove(mesh, out nuint variant)) ReleaseVariant(variant, ref failure);
        failure?.Throw();
    }

    /// <inheritdoc />
    public RmlTexture LoadTexture(string source) => RegisterTexture(_host.LoadTexture(source));

    /// <inheritdoc />
    public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
    {
        RmlCallbackTexture.ValidatePixels(pixels, width, height);
        var straight = new byte[pixels.Length];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            var color = ToStraight(new(pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]));
            straight[i] = color.Red;
            straight[i + 1] = color.Green;
            straight[i + 2] = color.Blue;
            straight[i + 3] = color.Alpha;
        }
        return UploadStraight(straight, width, height);
    }

    private nuint UploadStraight(ReadOnlySpan<byte> pixels, int width, int height) =>
        RegisterTexture(new(_host.GenerateTexture(pixels, width, height), width, height)).Handle;

    private RmlTexture RegisterTexture(RmlTexture texture)
    {
        if (texture.Handle == 0) return default;
        try
        {
            if (texture.Width <= 0 || texture.Height <= 0)
                throw new InvalidOperationException("The legacy host returned a texture with invalid dimensions.");
            long next = Interlocked.Increment(ref _nextTextureId);
            nuint id = checked((nuint)next);
            _textures.Add(id, new(texture.Handle));
            return new(id, texture.Width, texture.Height);
        }
        catch
        {
            try { _host.ReleaseTexture(texture.Handle); }
            catch { }
            throw;
        }
    }

    private AdaptedTexture ResolveTexture(nuint texture)
    {
        if (texture == 0) return _untextured;
        if (_textures.TryGetValue(texture, out var image)) return image;
        throw new ArgumentException("Unknown legacy adapter texture handle.", nameof(texture));
    }

    /// <inheritdoc />
    public void ReleaseTexture(nuint texture)
    {
        if (!_textures.Remove(texture, out var image)) return;
        foreach (var mesh in image.Variants.Keys) mesh.Textures.Remove(image);
        ExceptionDispatchInfo? failure = null;
        foreach (nuint variant in image.Variants.Values) ReleaseVariant(variant, ref failure);
        try { _host.ReleaseTexture(image.HostHandle); }
        catch (Exception error) { failure ??= ExceptionDispatchInfo.Capture(error); }
        failure?.Throw();
    }

    private void ReleaseVariant(nuint variant, ref ExceptionDispatchInfo? failure)
    {
        try { _host.ReleaseCompiledGeometry(variant); }
        catch (Exception error) { failure ??= ExceptionDispatchInfo.Capture(error); }
    }

    /// <inheritdoc />
    public void SetScissor(RmlClip? region)
    {
        // A rectangle update while normal scissoring is already enabled does not toggle the shared scissor.
        bool enable = region.HasValue;
        if (!enable || !_normalScissorEnabled) _effectiveScissorEnabled = enable;
        _normalScissorEnabled = enable;
        if (region is { } bounds) _scissorBounds = bounds;
        ApplyScissor();
    }

    /// <inheritdoc />
    public void EnableClipMask(bool enable)
    {
        _effectiveScissorEnabled = enable;
        ApplyScissor();
    }

    /// <inheritdoc />
    public void RenderToClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
        Vector2 translation)
    {
        if (operation is not (RmlClipMaskOperation.Set or RmlClipMaskOperation.Intersect)) return;
        _scissorBounds = GetMaskBounds(vertices, translation);
        ApplyScissor();
    }

    private void ApplyScissor() => _host.SetScissor(_effectiveScissorEnabled ? _scissorBounds : null);

    private static RmlClip GetMaskBounds(ReadOnlySpan<RmlVertex> vertices, Vector2 translation)
    {
        if (vertices.IsEmpty) return default;
        var min = vertices[0].Position;
        var max = min;
        foreach (var vertex in vertices)
        {
            var position = vertex.Position;
            if (!float.IsFinite(position.X) || !float.IsFinite(position.Y)) return default;
            min = Vector2.Min(min, position);
            max = Vector2.Max(max, position);
        }
        min += translation;
        max += translation;
        if (!float.IsFinite(min.X) || !float.IsFinite(min.Y) || !float.IsFinite(max.X) || !float.IsFinite(max.Y))
            return default;

        int left = TruncatePixel(min.X), top = TruncatePixel(min.Y);
        int right = TruncatePixel(max.X), bottom = TruncatePixel(max.Y);
        return new(left, top, (int)Math.Min(int.MaxValue, (long)right - left),
            (int)Math.Min(int.MaxValue, (long)bottom - top));
    }

    private static int TruncatePixel(float value) => (int)Math.Clamp((double)value, int.MinValue, int.MaxValue);

    /// <inheritdoc />
    public void SetTransform(Matrix4x4 transform) => _host.SetTransform(transform);

    private static RmlLegacyVertex[] ConvertVertices(ReadOnlySpan<RmlVertex> vertices)
    {
        var converted = new RmlLegacyVertex[vertices.Length];
        for (int i = 0; i < converted.Length; i++)
        {
            var vertex = vertices[i];
            converted[i] = new(vertex.Position, ToStraight(vertex.Color), vertex.TexCoord);
        }
        return converted;
    }

    private static RmlColor ToStraight(RmlColor color) =>
        color.Alpha == 0 ? new(255, 255, 255, 0) : color.ToNonPremultiplied();
}
