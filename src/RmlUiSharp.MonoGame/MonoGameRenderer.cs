using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NMatrix = System.Numerics.Matrix4x4;
using NVector2 = System.Numerics.Vector2;

namespace RmlUiSharp.MonoGame;

/// <summary>Renders RmlUi geometry to the current MonoGame render target.</summary>
/// <remarks>The host owns the device and must keep it alive until the session and renderer are disposed.</remarks>
public sealed class MonoGameRenderer : IRmlRenderer, IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly BasicEffect _effect;
    private readonly RasterizerState _clipped = new() { CullMode = CullMode.None, ScissorTestEnable = true };
    private readonly RasterizerState _unclipped = new() { CullMode = CullMode.None };
    private readonly Dictionary<nuint, Texture2D> _textures = [];
    private readonly Func<string, Stream?> _open;
    private NMatrix _transform = NMatrix.Identity;
    private RmlClip? _clip;
    private nuint _next;
    private bool _disposed;

    /// <summary>Creates a renderer on the supplied graphics device.</summary>
    /// <param name="device">The host-owned graphics device.</param>
    /// <param name="open">Opens a texture source. The returned stream is disposed after decoding. Defaults to opening a file.</param>
    public MonoGameRenderer(GraphicsDevice device, Func<string, Stream?>? open = null)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _effect = new BasicEffect(device) { VertexColorEnabled = true, LightingEnabled = false };
        _open = open ?? (source => File.Exists(source) ? File.OpenRead(source) : null);
    }

    /// <inheritdoc />
    public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform;

    /// <inheritdoc />
    public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, NVector2 translation, nuint texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (indices.Length % 3 != 0) throw new ArgumentException("Expected triangles.", nameof(indices));
        Texture2D? image = texture == 0 ? null : _textures.GetValueOrDefault(texture)
            ?? throw new ArgumentException("Unknown texture handle.", nameof(texture));
        if (indices.IsEmpty) return;
        var buffer = new VertexPositionColorTexture[indices.Length];
        for (int i = 0; i < indices.Length; i++)
        {
            if ((uint)indices[i] >= (uint)vertices.Length) throw new ArgumentOutOfRangeException(nameof(indices));
            var v = vertices[indices[i]];
            buffer[i] = new(new Vector3(v.Position.X, v.Position.Y, 0),
                new Color(v.Color.Red, v.Color.Green, v.Color.Blue, v.Color.Alpha),
                new Vector2(v.TexCoord.X, v.TexCoord.Y));
        }
        var blend = _device.BlendState;
        var depth = _device.DepthStencilState;
        var rasterizer = _device.RasterizerState;
        var sampler = _device.SamplerStates[0];
        var previousTexture = _device.Textures[0];
        var scissor = _device.ScissorRectangle;
        var indexBuffer = _device.Indices;
        try
        {
            _device.BlendState = BlendState.AlphaBlend;
            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = _clip is null ? _unclipped : _clipped;
            _device.SamplerStates[0] = SamplerState.LinearClamp;
            if (_clip is { } clip)
            {
                var bounds = _device.Viewport.Bounds;
                var region = Rectangle.Intersect(bounds, new Rectangle(clip.X, clip.Y, Math.Max(0, clip.Width), Math.Max(0, clip.Height)));
                if (region.IsEmpty) return;
                _device.ScissorRectangle = region;
            }
            var m = _transform;
            _effect.World = Matrix.CreateTranslation(translation.X, translation.Y, 0) * new Matrix(
                m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24,
                m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44);
            _effect.View = Matrix.Identity;
            _effect.Projection = Matrix.CreateOrthographicOffCenter(0, _device.Viewport.Width, _device.Viewport.Height, 0, 0, 1);
            _effect.TextureEnabled = image is not null;
            _effect.Texture = image;
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _device.DrawUserPrimitives(PrimitiveType.TriangleList, buffer, 0, buffer.Length / 3);
            }
        }
        finally
        {
            _device.BlendState = blend;
            _device.DepthStencilState = depth;
            _device.RasterizerState = rasterizer;
            _device.SamplerStates[0] = sampler;
            _device.Textures[0] = previousTexture;
            _device.ScissorRectangle = scissor;
            _device.Indices = indexBuffer;
        }
    }

    /// <inheritdoc />
    public RmlTexture LoadTexture(string source)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var stream = _open(source);
        if (stream is null) return default;
        var texture = Texture2D.FromStream(_device, stream, Premultiply);
        return new(Store(texture), texture.Width, texture.Height);
    }

    private static void Premultiply(byte[] pixels)
    {
        for (int i = 0; i + 3 < pixels.Length; i += 4)
        {
            int alpha = pixels[i + 3];
            pixels[i] = (byte)((pixels[i] * alpha + 127) / 255);
            pixels[i + 1] = (byte)((pixels[i + 1] * alpha + 127) / 255);
            pixels[i + 2] = (byte)((pixels[i + 2] * alpha + 127) / 255);
        }
    }

    /// <inheritdoc />
    public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (width <= 0 || height <= 0 || (long)width * height * 4 != pixels.Length) return 0;
        var texture = new Texture2D(_device, width, height, false, SurfaceFormat.Color);
        try { texture.SetData(pixels.ToArray()); return Store(texture); }
        catch { texture.Dispose(); throw; }
    }

    private nuint Store(Texture2D texture)
    {
        var handle = checked(++_next);
        _textures.Add(handle, texture);
        return handle;
    }

    /// <inheritdoc />
    public void ReleaseTexture(nuint texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_textures.Remove(texture, out var value)) value.Dispose();
    }

    /// <inheritdoc />
    public void SetScissor(RmlClip? region) { ObjectDisposedException.ThrowIf(_disposed, this); _clip = region; }
    /// <inheritdoc />
    public void SetTransform(NMatrix transform) { ObjectDisposedException.ThrowIf(_disposed, this); _transform = transform; }

    /// <summary>Releases renderer-owned textures and effect, leaving the graphics device alive.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        foreach (var texture in _textures.Values) texture.Dispose();
        _textures.Clear();
        _effect.Dispose();
        _clipped.Dispose();
        _unclipped.Dispose();
        _disposed = true;
    }
}
