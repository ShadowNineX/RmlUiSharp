using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Framework.Utilities;
using NMatrix = System.Numerics.Matrix4x4;
using NVector2 = System.Numerics.Vector2;

namespace RmlUiSharp.MonoGame;

/// <summary>Renders RmlUi geometry to the current MonoGame render target.</summary>
/// <remarks>The host owns the device and must keep it alive until the session and renderer are disposed.</remarks>
public sealed partial class MonoGameRenderer : IRmlRenderer, IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly BasicEffect _effect;
    private readonly RasterizerState _clipped = new() { CullMode = CullMode.None, ScissorTestEnable = true };
    private readonly RasterizerState _unclipped = new() { CullMode = CullMode.None };
    private readonly Dictionary<nuint, TextureEntry> _textures = [];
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

    private readonly record struct TextureEntry(Texture2D Texture, bool Owned);

    /// <summary>Creates a renderer on the supplied graphics device.</summary>
    /// <param name="device">The host-owned graphics device.</param>
    /// <param name="open">Opens a texture source. The returned stream is disposed after decoding. Defaults to opening a file.</param>
    /// <param name="enableStencilClipMask">Enable clip masks using the host target's stencil attachment.</param>
    public MonoGameRenderer(GraphicsDevice device, Func<string, Stream?>? open = null, bool enableStencilClipMask = false)
        : this(device, open, enableStencilClipMask, false)
    {
    }

    /// <summary>Creates a renderer with offscreen layers, capture, filters, and shaders.</summary>
    /// <param name="device">The host-owned graphics device.</param>
    /// <param name="open">Opens a texture source. The returned stream is disposed after decoding. Defaults to opening a file.</param>
    /// <param name="enableStencilClipMask">Enable clip masks. The host target must have a stencil attachment.</param>
    /// <returns>A renderer that draws to a single preserved color render target with a full-target viewport.</returns>
    /// <exception cref="PlatformNotSupportedException">The backend has no matching embedded layer effects.</exception>
    public static MonoGameRenderer CreateWithLayers(GraphicsDevice device, Func<string, Stream?>? open = null,
        bool enableStencilClipMask = false) => new(device, open, enableStencilClipMask, true);

    private MonoGameRenderer(GraphicsDevice device, Func<string, Stream?>? open, bool enableStencilClipMask, bool enableLayers)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        if (enableLayers) _effectSuffix = LayerEffectSuffix(PlatformInfo.GraphicsBackend, device.GraphicsProfile);
        _effect = new BasicEffect(device) { VertexColorEnabled = true, LightingEnabled = false };
        _open = open ?? (source => File.Exists(source) ? File.OpenRead(source) : null);
        _stencilClipMask = enableStencilClipMask;
        _enableLayers = enableLayers;
    }

    /// <inheritdoc />
    public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform |
        (_stencilClipMask ? RmlRendererCapabilities.ClipMask : RmlRendererCapabilities.None) |
        (_enableLayers ? RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters | RmlRendererCapabilities.Shaders : RmlRendererCapabilities.None);

    /// <inheritdoc />
    public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, NVector2 translation, nuint texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_enableLayers && _layers.Count == 0) RequireBaseTarget();
        Texture2D? image = null;
        if (texture != 0)
        {
            if (!_textures.TryGetValue(texture, out var entry))
                throw new ArgumentException("Unknown texture handle.", nameof(texture));
            image = entry.Texture;
        }
        DrawCore(vertices, indices, translation, image, GetDrawStencil(), BlendState.AlphaBlend, _transform, _clip);
    }

    private void DrawCore(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, NVector2 translation, Texture2D? image,
        DepthStencilState stencil, BlendState blendMode, NMatrix transform, RmlClip? clip, Effect? effect = null)
    {
        if (indices.Length % 3 != 0) throw new ArgumentException("Expected triangles.", nameof(indices));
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
        var m = transform;
        var world = Matrix.CreateTranslation(translation.X, translation.Y, 0) * new Matrix(
            m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24,
            m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44);
        var sampling = image is null ? SamplerState.LinearClamp : SamplerState.LinearWrap;
        DrawTriangles(buffer, image, stencil, blendMode, world, clip, sampling, effect);
    }

    private void DrawTriangles(VertexPositionColorTexture[] buffer, Texture2D? image, DepthStencilState stencil,
        BlendState blendMode, Matrix world, RmlClip? clip, SamplerState sampling, Effect? effect = null)
    {
        var viewport = _device.Viewport;
        var region = ResolveClip(clip, viewport.Bounds);
        if (region.IsEmpty) return;
        var blend = _device.BlendState;
        var blendFactor = _device.BlendFactor;
        var depth = _device.DepthStencilState;
        var rasterizer = _device.RasterizerState;
        var sampler = _device.SamplerStates[0];
        var previousTexture = _device.Textures[0];
        var scissor = _device.ScissorRectangle;
        var indexBuffer = _device.Indices;
        try
        {
            _device.BlendState = blendMode;
            _device.DepthStencilState = stencil;
            _device.RasterizerState = clip is null ? _unclipped : _clipped;
            _device.SamplerStates[0] = sampling;
            if (clip is not null) _device.ScissorRectangle = region;

            // Match RmlUi's orthographic camera depth range, including RCSS transforms with positive and negative Z.
            var projection = Matrix.CreateOrthographicOffCenter(0, viewport.Width, viewport.Height, 0, -10_000, 10_000);
            if (effect is null)
            {
                _effect.World = world;
                _effect.View = Matrix.Identity;
                _effect.Projection = projection;
                _effect.TextureEnabled = image is not null;
                _effect.Texture = image;
            }
            else
            {
                effect.Parameters["Projection"].SetValue(world * projection);
                effect.Parameters["SourceTexture"]?.SetValue(image);
            }
            foreach (var pass in (effect ?? _effect).CurrentTechnique.Passes)
            {
                pass.Apply();
                _device.DrawUserPrimitives(PrimitiveType.TriangleList, buffer, 0, buffer.Length / 3);
            }
        }
        finally
        {
            _effect.Texture = null;
            effect?.Parameters["SourceTexture"]?.SetValue((Texture2D?)null);
            _device.BlendState = blend;
            _device.BlendFactor = blendFactor;
            _device.DepthStencilState = depth;
            _device.RasterizerState = rasterizer;
            _device.SamplerStates[0] = sampler;
            _device.Textures[0] = previousTexture;
            _device.ScissorRectangle = scissor;
            _device.Indices = indexBuffer;
        }
    }

    private static Rectangle ResolveClip(RmlClip? clip, Rectangle bounds)
    {
        if (clip is not { } region) return bounds;
        if (region.Width <= 0 || region.Height <= 0) return Rectangle.Empty;
        int left = Math.Max(bounds.Left, region.X), top = Math.Max(bounds.Top, region.Y);
        int right = (int)Math.Min(bounds.Right, (long)region.X + region.Width);
        int bottom = (int)Math.Min(bounds.Bottom, (long)region.Y + region.Height);
        return right <= left || bottom <= top ? Rectangle.Empty : new(left, top, right - left, bottom - top);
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

    /// <summary>Registers a host-owned texture for use by this renderer without copying its pixels.</summary>
    /// <param name="texture">A live texture on the renderer's graphics device with premultiplied color.</param>
    /// <returns>A fresh renderer handle and the texture's pixel dimensions.</returns>
    /// <remarks>The host keeps the texture alive while the handle can be used and disposes it when finished.
    /// Release the handle with <see cref="ReleaseTexture"/> or return it from a callback texture factory to
    /// let RmlUi release it. Finish any writes to the texture and unbind it as a render target before drawing UI.</remarks>
    public RmlTexture BorrowTexture(Texture2D texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(texture);
        ObjectDisposedException.ThrowIf(texture.IsDisposed, texture);
        ObjectDisposedException.ThrowIf(_device.IsDisposed, _device);
        if (!ReferenceEquals(texture.GraphicsDevice, _device))
            throw new ArgumentException("The texture belongs to another graphics device.", nameof(texture));
        return new(Store(texture, owned: false), texture.Width, texture.Height);
    }

    private nuint Store(Texture2D texture, bool owned = true)
    {
        var handle = checked(++_next);
        _textures.Add(handle, new(texture, owned));
        return handle;
    }

    /// <inheritdoc />
    public void ReleaseTexture(nuint texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_textures.Remove(texture, out var entry) && entry.Owned) entry.Texture.Dispose();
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

    private sealed record MaskGeometry(RmlClipMaskOperation Operation, RmlVertex[] Vertices, int[] Indices,
        NVector2 Translation, NMatrix Transform, RmlClip? Clip);

    private readonly List<MaskGeometry> _maskGeometry = [];
    private bool _maskDirty;

    private DepthStencilState GetDrawStencil()
    {
        if (!_maskEnabled) return DepthStencilState.None;
        if (_maskReference == 0) throw new InvalidOperationException("Set a clip mask before drawing with it enabled.");
        RestoreMask();
        return StencilState(MaskMode.Test, _maskReference);
    }

    private void RestoreMask()
    {
        if (!_maskDirty) return;
        // MonoGame gives each render target its own stencil. Replay the current mask after switching targets.
        int reference = 0;
        foreach (var geometry in _maskGeometry)
            reference = DrawMask(geometry.Operation, geometry.Vertices, geometry.Indices, geometry.Translation, geometry.Transform, geometry.Clip, reference);
        _maskDirty = false;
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

        if (_enableLayers && _layers.Count == 0) RequireBaseTarget();
        if (operation == RmlClipMaskOperation.Intersect) RestoreMask();
        var savedGeometry = _enableLayers ? new MaskGeometry(operation, vertices.ToArray(), indices.ToArray(), translation, _transform, _clip) : null;
        _maskReference = DrawMask(operation, vertices, indices, translation, _transform, _clip, _maskReference);
        _maskDirty = false;
        if (savedGeometry is not null)
        {
            if (operation != RmlClipMaskOperation.Intersect) _maskGeometry.Clear();
            _maskGeometry.Add(savedGeometry);
        }
    }

    private int DrawMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
        NVector2 translation, NMatrix transform, RmlClip? clip, int reference)
    {
        if (operation != RmlClipMaskOperation.Intersect)
        {
            float width = _device.Viewport.Width, height = _device.Viewport.Height;
            ReadOnlySpan<RmlVertex> quad = [new(new(0, 0), new(255, 255, 255), default), new(new(width, 0), new(255, 255, 255), default),
                new(new(width, height), new(255, 255, 255), default), new(new(0, height), new(255, 255, 255), default)];
            DrawCore(quad, [0, 1, 2, 0, 2, 3], NVector2.Zero, null,
                StencilState(MaskMode.Replace, operation == RmlClipMaskOperation.Set ? 0 : 1), _maskBlend, NMatrix.Identity, _enableLayers ? null : clip);
            DrawCore(vertices, indices, translation, null, StencilState(MaskMode.Replace, operation == RmlClipMaskOperation.Set ? 1 : 0),
                _maskBlend, transform, clip);
            return 1;
        }
        DrawCore(vertices, indices, translation, null, StencilState(MaskMode.Intersect, reference), _maskBlend, transform, clip);
        return reference + 1;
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

    /// <summary>Releases renderer-owned resources. Restores the host target if any layers remain pushed.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        DisposeLayers();
        DisposeShaders();
        foreach (var entry in _textures.Values)
            if (entry.Owned) entry.Texture.Dispose();
        _textures.Clear();
        _effect.Dispose();
        _clipped.Dispose();
        _unclipped.Dispose();
        _maskBlend.Dispose();
        foreach (var state in _stencilStates.Values) state.Dispose();
        _disposed = true;
    }
}
