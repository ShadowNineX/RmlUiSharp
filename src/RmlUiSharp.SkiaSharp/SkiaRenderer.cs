using System.Numerics;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp;

/// <summary>Renders RmlUi triangles to a host-owned Skia canvas.</summary>
/// <remarks>Use on the RmlUi session thread. Dispose after the session releases its textures.</remarks>
public sealed class SkiaRenderer : IRmlRenderer, IDisposable
{
    private readonly Dictionary<nuint, SKImage> _textures = [];
    private readonly Func<string, SKBitmap?> _load;
    private nuint _next;
    private RmlClip? _clip;
    private Matrix4x4 _transform = Matrix4x4.Identity;
    private bool _disposed;

    /// <summary>Creates a renderer with a host-owned canvas and optional image loader.</summary>
    /// <param name="canvas">The destination canvas, which remains owned by the caller.</param>
    /// <param name="load">Loads a bitmap for a texture source. The renderer disposes the returned bitmap. Defaults to decoding a file.</param>
    public SkiaRenderer(SKCanvas canvas, Func<string, SKBitmap?>? load = null)
    {
        Canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
        _load = load ?? SKBitmap.Decode;
    }

    /// <summary>Gets the host-owned destination canvas.</summary>
    public SKCanvas Canvas { get; }

    /// <inheritdoc />
    public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures |
        RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform;

    /// <inheritdoc />
    public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (indices.Length % 3 != 0) throw new ArgumentException("Expected triangles.", nameof(indices));
        SKImage? image = texture == 0 ? null : _textures.GetValueOrDefault(texture)
            ?? throw new ArgumentException("Unknown texture handle.", nameof(texture));
        var points = new SKPoint[indices.Length];
        var colors = new SKColor[indices.Length];
        var coordinates = image is null ? null : new SKPoint[indices.Length];
        for (int i = 0; i < indices.Length; i++)
        {
            if ((uint)indices[i] >= (uint)vertices.Length) throw new ArgumentOutOfRangeException(nameof(indices));
            var v = vertices[indices[i]];
            points[i] = new(v.Position.X, v.Position.Y);
            colors[i] = Straight(v.Color);
            if (coordinates is not null) coordinates[i] = new(v.TexCoord.X * image!.Width, v.TexCoord.Y * image.Height);
        }
        if (indices.IsEmpty) return;
        using var mesh = SKVertices.CreateCopy(SKVertexMode.Triangles, points, coordinates, colors);
        using var paint = new SKPaint { IsAntialias = false, Color = SKColors.White };
        using var shader = image?.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp);
        paint.Shader = shader;
        int save = Canvas.Save();
        try
        {
            if (_clip is { } clip)
                Canvas.ClipRect(new SKRect(clip.X, clip.Y, clip.X + clip.Width, clip.Y + clip.Height));
            var m = _transform;
            var matrix = new SKMatrix(m.M11, m.M21, m.M41, m.M12, m.M22, m.M42, m.M14, m.M24, m.M44);
            Canvas.Concat(in matrix);
            Canvas.Translate(translation.X, translation.Y);
            Canvas.DrawVertices(mesh, SKBlendMode.Modulate, paint);
        }
        finally { Canvas.RestoreToCount(save); }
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
        if (width <= 0 || height <= 0 || (long)width * height * 4 != pixels.Length) return 0;
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        if (bitmap.GetPixels() == IntPtr.Zero) return 0;
        pixels.CopyTo(bitmap.GetPixelSpan());
        var image = SKImage.FromBitmap(bitmap);
        return image is null ? 0 : Store(image);
    }

    private nuint Store(SKImage image)
    {
        var handle = checked(++_next);
        _textures.Add(handle, image);
        return handle;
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

    /// <summary>Releases remaining textures. The canvas remains owned by the host.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        foreach (var image in _textures.Values) image.Dispose();
        _textures.Clear();
        _disposed = true;
    }
}
