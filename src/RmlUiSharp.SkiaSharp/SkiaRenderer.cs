using System.Numerics;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp;

/// <summary>Renders RmlUi triangles to a host-owned Skia canvas.</summary>
/// <remarks>Use on the RmlUi session thread. Dispose after the session releases its textures.</remarks>
public sealed partial class SkiaRenderer : IRmlCompiledGeometryRenderer, IDisposable
{
    private readonly Dictionary<nuint, SKImage> _textures = [];
    private readonly Dictionary<nuint, SKVertices> _geometry = [];
    private readonly Func<string, SKBitmap?> _load;
    private readonly Func<SKImage?>? _snapshot;
    private readonly bool _canSnapshot;
    private bool _ownsCanvas;
    private nuint _next;
    private nuint _nextGeometry;
    private RmlClip? _clip;
    private Matrix4x4 _transform = Matrix4x4.Identity;
    private bool _disposed;

    /// <summary>Creates a renderer with a host-owned canvas and optional image loader.</summary>
    /// <param name="canvas">The destination canvas, which remains owned by the caller.</param>
    /// <param name="load">Loads a bitmap for a texture source. The renderer disposes the returned bitmap. Defaults to decoding a file.</param>
    /// <param name="snapshot">Optional snapshot of the base canvas. Return an owned image; required for layers when the canvas has no surface.</param>
    public SkiaRenderer(SKCanvas canvas, Func<string, SKBitmap?>? load = null, Func<SKImage?>? snapshot = null)
    {
        Canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
        _load = load ?? SKBitmap.Decode;
        _snapshot = snapshot;
        _canSnapshot = snapshot is not null || canvas.Surface is not null;
    }

    /// <summary>Creates a renderer with an owned canvas over a host-owned bitmap.</summary>
    /// <param name="bitmap">Raster target; keep it alive until after the renderer is disposed.</param>
    /// <param name="load">Optional source bitmap loader.</param>
    /// <returns>A renderer that disposes its canvas but not the bitmap.</returns>
    public static SkiaRenderer FromBitmap(SKBitmap bitmap, Func<string, SKBitmap?>? load = null)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var canvas = new SKCanvas(bitmap);
        try
        {
            return new SkiaRenderer(canvas, load, () =>
            {
                using var pixels = bitmap.PeekPixels();
                return pixels is null ? null : SKImage.FromPixelCopy(pixels);
            }) { _ownsCanvas = true };
        }
        catch { canvas.Dispose(); throw; }
    }

    /// <summary>Gets the host-owned destination canvas.</summary>
    public SKCanvas Canvas { get; }

    /// <inheritdoc />
    public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures |
        RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform | RmlRendererCapabilities.ClipMask |
        RmlRendererCapabilities.Shaders | (_canSnapshot ? RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters : 0);

    /// <inheritdoc />
    public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        => DrawCore(vertices, indices, translation, texture, null);

    private void DrawCore(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture,
        SKShader? effect, bool vertexAlphaOnly = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var image = GetTextureImage(texture);
        using var mesh = CreateMesh(vertices, indices, vertexAlphaOnly);
        if (mesh is not null) DrawMesh(mesh, translation, image, effect);
    }

    /// <inheritdoc />
    public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var mesh = CreateMesh(vertices, indices);
        if (mesh is null) return 0;
        try
        {
            var handle = checked(++_nextGeometry);
            _geometry.Add(handle, mesh);
            return handle;
        }
        catch { mesh.Dispose(); throw; }
    }

    /// <inheritdoc />
    public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_geometry.TryGetValue(geometry, out var mesh)) throw new ArgumentException("Unknown geometry handle.", nameof(geometry));
        DrawMesh(mesh, translation, GetTextureImage(texture), null);
    }

    /// <inheritdoc />
    public void ReleaseGeometry(nuint geometry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_geometry.Remove(geometry, out var mesh)) mesh.Dispose();
    }

    private SKImage? GetTextureImage(nuint texture) => texture == 0 ? null : _textures.GetValueOrDefault(texture)
        ?? throw new ArgumentException("Unknown texture handle.", nameof(texture));

    private static SKVertices? CreateMesh(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, bool vertexAlphaOnly = false)
    {
        if (indices.Length % 3 != 0) throw new ArgumentException("Expected triangles.", nameof(indices));
        if (indices.IsEmpty) return null;
        var points = new SKPoint[indices.Length];
        var colors = new SKColor[indices.Length];
        var coordinates = new SKPoint[indices.Length];
        for (int i = 0; i < indices.Length; i++)
        {
            if ((uint)indices[i] >= (uint)vertices.Length) throw new ArgumentOutOfRangeException(nameof(indices));
            var v = vertices[indices[i]];
            points[i] = new(v.Position.X, v.Position.Y);
            colors[i] = vertexAlphaOnly ? new SKColor(255, 255, 255, v.Color.Alpha) : Straight(v.Color);
            coordinates[i] = new(v.TexCoord.X, v.TexCoord.Y);
        }
        return SKVertices.CreateCopy(SKVertexMode.Triangles, points, coordinates, colors);
    }

    private void DrawMesh(SKVertices mesh, Vector2 translation, SKImage? image, SKShader? effect)
    {
        using var paint = new SKPaint { IsAntialias = false, Color = SKColors.White };
        // Map image pixels into the mesh's normalized UV space. A retained mesh can use any image.
        using var shader = image?.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat,
            new SKSamplingOptions(SKFilterMode.Linear), SKMatrix.CreateScale(1f / image.Width, 1f / image.Height));
        paint.Shader = effect ?? shader;
        var canvas = CurrentCanvas;
        int save = canvas.Save();
        try
        {
            if (_clip is { } clip)
                canvas.ClipRect(new SKRect(clip.X, clip.Y, clip.X + clip.Width, clip.Y + clip.Height));
            ApplyClipMask(canvas);
            var m = _transform;
            var matrix = new SKMatrix(m.M11, m.M21, m.M41, m.M12, m.M22, m.M42, m.M14, m.M24, m.M44);
            canvas.Concat(in matrix);
            canvas.Translate(translation.X, translation.Y);
            canvas.DrawVertices(mesh, SKBlendMode.Modulate, paint);
        }
        finally { canvas.RestoreToCount(save); }
    }

    private static SKColor Straight(RmlColor color)
    {
        if (color.Alpha == 0) return SKColors.Transparent;
        static byte Channel(byte c, byte a) => (byte)Math.Min(255, (c * 255 + a / 2) / a);
        return new(Channel(color.Red, color.Alpha), Channel(color.Green, color.Alpha),
            Channel(color.Blue, color.Alpha), color.Alpha);
    }

    /// <inheritdoc />
    public RmlTexture LoadTexture(string source)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var bitmap = _load(source);
        if (bitmap is null) return default;
        var image = SKImage.FromBitmap(bitmap);
        if (image is null) return default;
        return new(Store(image), image.Width, image.Height);
    }

    /// <inheritdoc />
    public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (width <= 0 || height <= 0 || pixels.Length % 4 != 0 || (long)width * height != pixels.Length / 4) return 0;
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        if (bitmap.GetPixels() == IntPtr.Zero) return 0;
        pixels.CopyTo(bitmap.GetPixelSpan());
        var image = SKImage.FromBitmap(bitmap);
        return image is null ? 0 : Store(image);
    }

    private nuint Store(SKImage image)
    {
        try
        {
            var handle = checked(++_next);
            _textures.Add(handle, image);
            return handle;
        }
        catch { image.Dispose(); throw; }
    }

    /// <inheritdoc />
    public void ReleaseTexture(nuint texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_textures.Remove(texture, out var image)) image.Dispose();
    }

    /// <inheritdoc />
    public void SetScissor(RmlClip? region) { ObjectDisposedException.ThrowIf(_disposed, this); _clip = region; }

    /// <inheritdoc />
    public void SetTransform(Matrix4x4 transform) { ObjectDisposedException.ThrowIf(_disposed, this); _transform = transform; }

    /// <summary>Releases remaining resources and any canvas created by <see cref="FromBitmap"/>.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        foreach (var mesh in _geometry.Values) mesh.Dispose();
        _geometry.Clear();
        foreach (var image in _textures.Values) image.Dispose();
        _textures.Clear();
        DisposeEffects();
        if (_ownsCanvas) Canvas.Dispose();
        _disposed = true;
    }
}
