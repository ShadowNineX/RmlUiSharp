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
    private readonly bool _stencilClipMask;
    private readonly BlendState _maskBlend = new() { ColorWriteChannels = ColorWriteChannels.None };
    private enum MaskMode { Replace, Intersect, Test }
    private readonly Dictionary<(MaskMode Mode, int Reference), DepthStencilState> _stencilStates = [];
    private bool _maskEnabled;
    private int _maskReference;
    private NMatrix _transform = NMatrix.Identity;
    private RmlClip? _clip;
    private nuint _next;
    private bool _disposed;

    /// <summary>Creates a renderer on the supplied graphics device.</summary>
    /// <param name="device">The host-owned graphics device.</param>
    /// <param name="open">Opens a texture source. The returned stream is disposed after decoding. Defaults to opening a file.</param>
    /// <param name="enableStencilClipMask">Enable clip masks using the host target's stencil attachment.</param>
    public MonoGameRenderer(GraphicsDevice device, Func<string, Stream?>? open = null, bool enableStencilClipMask = false)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _effect = new BasicEffect(device) { VertexColorEnabled = true, LightingEnabled = false };
        _open = open ?? (source => File.Exists(source) ? File.OpenRead(source) : null);
        _stencilClipMask = enableStencilClipMask;
    }

    /// <inheritdoc />
    public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform |
        (_stencilClipMask ? RmlRendererCapabilities.ClipMask : RmlRendererCapabilities.None);

    /// <inheritdoc />
    public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, NVector2 translation, nuint texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_maskEnabled && _maskReference == 0) throw new InvalidOperationException("Set a clip mask before drawing with it enabled.");
        DrawCore(vertices, indices, translation, texture, _maskEnabled ? StencilState(MaskMode.Test, _maskReference) : DepthStencilState.None, false, _transform);
    }

    private void DrawCore(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, NVector2 translation, nuint texture,
        DepthStencilState stencil, bool mask, NMatrix transform)
    {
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
            _device.BlendState = mask ? _maskBlend : BlendState.AlphaBlend;
            _device.DepthStencilState = stencil;
            _device.RasterizerState = _clip is null ? _unclipped : _clipped;
            _device.SamplerStates[0] = SamplerState.LinearClamp;
            if (_clip is { } clip)
            {
                var bounds = _device.Viewport.Bounds;
                var region = Rectangle.Intersect(bounds, new Rectangle(clip.X, clip.Y, Math.Max(0, clip.Width), Math.Max(0, clip.Height)));
                if (region.IsEmpty) return;
                _device.ScissorRectangle = region;
            }
            var m = transform;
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

    /// <inheritdoc />
    public void EnableClipMask(bool enable)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _maskEnabled = _stencilClipMask && enable;
    }

    /// <inheritdoc />
    public void RenderToClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, NVector2 translation)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_stencilClipMask) return;
        if (!_maskEnabled) throw new InvalidOperationException("Enable the clip mask before updating it.");
        if (!Enum.IsDefined(operation)) throw new ArgumentOutOfRangeException(nameof(operation));
        if (indices.Length % 3 != 0) throw new ArgumentException("Expected triangles.", nameof(indices));
        foreach (var index in indices)
            if ((uint)index >= (uint)vertices.Length) throw new ArgumentOutOfRangeException(nameof(indices));
        if (operation == RmlClipMaskOperation.Intersect && _maskReference == 0)
            throw new InvalidOperationException("Set a clip mask before intersecting it.");
        if (operation == RmlClipMaskOperation.Intersect && _maskReference == byte.MaxValue)
            throw new InvalidOperationException("The 8-bit stencil mask cannot represent another intersection.");

        if (operation != RmlClipMaskOperation.Intersect)
        {
            float width = _device.Viewport.Width, height = _device.Viewport.Height;
            ReadOnlySpan<RmlVertex> quad = [new(new(0, 0), new(255, 255, 255), default), new(new(width, 0), new(255, 255, 255), default),
                new(new(width, height), new(255, 255, 255), default), new(new(0, height), new(255, 255, 255), default)];
            DrawCore(quad, [0, 1, 2, 0, 2, 3], NVector2.Zero, 0,
                StencilState(MaskMode.Replace, operation == RmlClipMaskOperation.Set ? 0 : 1), true, NMatrix.Identity);
            DrawCore(vertices, indices, translation, 0, StencilState(MaskMode.Replace, operation == RmlClipMaskOperation.Set ? 1 : 0), true, _transform);
            _maskReference = 1;
        }
        else
        {
            DrawCore(vertices, indices, translation, 0, StencilState(MaskMode.Intersect, _maskReference), true, _transform);
            _maskReference++;
        }
    }

    private DepthStencilState StencilState(MaskMode mode, int reference)
    {
        if (_stencilStates.TryGetValue((mode, reference), out var state)) return state;
        state = new DepthStencilState
        {
            DepthBufferEnable = false,
            DepthBufferWriteEnable = false,
            StencilEnable = true,
            ReferenceStencil = reference,
            StencilFunction = mode == MaskMode.Replace ? CompareFunction.Always : CompareFunction.Equal,
            StencilPass = mode switch { MaskMode.Replace => StencilOperation.Replace, MaskMode.Intersect => StencilOperation.IncrementSaturation, _ => StencilOperation.Keep }
        };
        _stencilStates.Add((mode, reference), state);
        return state;
    }

    /// <summary>Releases renderer-owned textures and effect, leaving the graphics device alive.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        foreach (var texture in _textures.Values) texture.Dispose();
        _textures.Clear();
        _effect.Dispose();
        _clipped.Dispose();
        _unclipped.Dispose();
        _maskBlend.Dispose();
        foreach (var state in _stencilStates.Values) state.Dispose();
        _disposed = true;
    }
}
