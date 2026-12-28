using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RmlUiSharp.MonoGame;

public sealed partial class MonoGameRenderer
{
    private sealed record Layer(nuint Handle, RenderTarget2D Target);
    private readonly record struct TargetState(RenderTarget2D Target, Viewport Viewport, Rectangle Scissor);
    private readonly record struct LayerFilter(float Opacity, RenderTarget2D? Mask = null, ColorMatrix? Color = null,
        float Sigma = 0, Shadow? Shadow = null)
    {
        public bool NeedsIntermediate => Color.HasValue || Shadow.HasValue || Sigma >= .1f;
    }

    private readonly bool _enableLayers;
    private readonly List<Layer> _layers = [];
    private readonly Dictionary<nuint, LayerFilter> _filters = [];
    private readonly RenderTargetBinding[] _baseBinding = new RenderTargetBinding[1];
    private readonly BlendState _multiplyDestination = new()
    {
        ColorSourceBlend = Blend.Zero,
        AlphaSourceBlend = Blend.Zero,
        ColorDestinationBlend = Blend.SourceAlpha,
        AlphaDestinationBlend = Blend.SourceAlpha
    };
    private RenderTarget2D? _baseTarget;
    private nuint _nextLayer;
    private nuint _nextFilter;

    /// <inheritdoc />
    public nuint PushLayer()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_enableLayers) return 0;
        var previous = CaptureTarget();
        var target = CreateTarget(previous.Target.Width, previous.Target.Height, _stencilClipMask);
        try
        {
            var handle = checked(++_nextLayer);
            BindTarget(target);
            ClearTarget();
            _device.Viewport = previous.Viewport;
            _device.ScissorRectangle = previous.Scissor;
            _layers.Add(new(handle, target));
            _baseTarget ??= previous.Target;
            return handle;
        }
        catch
        {
            try { RestoreTarget(previous); }
            finally { target.Dispose(); }
            throw;
        }
    }

    /// <inheritdoc />
    public void PopLayer()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_enableLayers) return;
        if (_layers.Count == 0) throw new InvalidOperationException("There is no layer to pop.");
        var layer = _layers[^1];
        var parent = _layers.Count > 1 ? _layers[^2].Target : _baseTarget!;
        RestoreTarget(new(parent, _device.Viewport, _device.ScissorRectangle));
        _layers.RemoveAt(_layers.Count - 1);
        if (_layers.Count == 0) _baseTarget = null;
        layer.Target.Dispose();
    }

    /// <inheritdoc />
    public void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filters)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_enableLayers) return;
        if (!Enum.IsDefined(blendMode)) throw new ArgumentOutOfRangeException(nameof(blendMode));
        var previous = CaptureTarget();
        var input = FindLayer(source, nameof(source));
        var output = FindLayer(destination, nameof(destination));
        bool needsIntermediate = false;
        foreach (var filter in filters)
        {
            if (!_filters.TryGetValue(filter, out var item)) throw new ArgumentException("Unknown filter handle.", nameof(filters));
            needsIntermediate |= item.NeedsIntermediate;
        }

        var bounds = input.Bounds;
        if (ResolveClip(_clip, bounds).IsEmpty) return;
        // A separate texture avoids sampling from the active render target during in-place compositing.
        using var scratch = source == destination || !filters.IsEmpty ? CreateTarget(bounds.Width, bounds.Height) : null;
        using var intermediate = needsIntermediate ? CreateTarget(bounds.Width, bounds.Height) : null;
        try
        {
            if (scratch is not null)
            {
                BindTarget(scratch);
                CopySurface(input, bounds, bounds, BlendState.Opaque, DepthStencilState.None, _clip);
                input = RenderFilterChain(scratch, intermediate, filters, bounds);
            }
            if (!ReferenceEquals(output, previous.Target) || scratch is not null) BindTarget(output);
            CopySurface(input, bounds, bounds, blendMode == RmlBlendMode.Blend ? BlendState.AlphaBlend : BlendState.Opaque,
                GetDrawStencil(), _clip);
        }
        finally
        {
            RestoreTarget(previous);
        }
    }

    /// <inheritdoc />
    public nuint SaveLayerAsTexture()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_enableLayers || _clip is not { Width: > 0, Height: > 0 } clip) return 0;
        var previous = CaptureTarget();
        var source = ResolveClip(clip, previous.Target.Bounds);
        if (source.Width != clip.Width || source.Height != clip.Height) return 0;
        var texture = CaptureSurface(previous, source, new(0, 0, source.Width, source.Height), null);
        try { return Store(texture); }
        catch { texture.Dispose(); throw; }
    }

    /// <inheritdoc />
    public nuint SaveLayerAsMaskImage()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_enableLayers) return 0;
        var previous = CaptureTarget();
        var mask = CaptureSurface(previous, previous.Target.Bounds, previous.Target.Bounds, _clip);
        try { return StoreFilter(new(1, mask)); }
        catch { mask.Dispose(); throw; }
    }

    private RenderTarget2D CaptureSurface(TargetState previous, Rectangle source, Rectangle destination, RmlClip? clip)
    {
        var surface = CreateTarget(destination.Width, destination.Height);
        try
        {
            try
            {
                BindTarget(surface);
                ClearTarget();
                CopySurface(previous.Target, source, destination, BlendState.Opaque, DepthStencilState.None, clip);
            }
            finally
            {
                RestoreTarget(previous);
            }
            return surface;
        }
        catch
        {
            surface.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public nuint CompileFilter(string name, RmlFilterParameters parameters)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_enableLayers || !float.IsFinite(parameters.Value)) return 0;
        if (name == "opacity") return StoreFilter(new(Math.Clamp(parameters.Value, 0, 1)));
        if (name is "blur" or "drop-shadow") return CompileSpatialFilter(name, parameters);
        if (MakeColorMatrix(name, parameters.Value) is not { } matrix) return 0;
        _colorMatrixEffect ??= LoadEffect("RmlUiSharp.MonoGame.ColorMatrix.mgfxo");
        return StoreFilter(new(1, Color: matrix));
    }

    private nuint StoreFilter(LayerFilter filter)
    {
        var handle = checked(++_nextFilter);
        _filters.Add(handle, filter);
        return handle;
    }

    /// <inheritdoc />
    public void ReleaseFilter(nuint filter)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_filters.Remove(filter, out var item)) item.Mask?.Dispose();
    }

    private void ApplyFilter(LayerFilter filter, Rectangle bounds)
    {
        if (filter.Mask is { } mask && mask.Bounds != bounds)
            throw new InvalidOperationException("Mask images must match the layer dimensions.");
        CopySurface(filter.Mask, bounds, bounds, _multiplyDestination, DepthStencilState.None, _clip,
            new Color(1f, 1f, 1f, filter.Opacity));
    }

    private RenderTarget2D RenderFilterChain(RenderTarget2D source, RenderTarget2D? intermediate, ReadOnlySpan<nuint> filters, Rectangle bounds)
    {
        foreach (var handle in filters)
        {
            var filter = _filters[handle];
            if (!filter.NeedsIntermediate)
            {
                ApplyFilter(filter, bounds);
                continue;
            }

            if (filter.Color is { } matrix) ApplyColorMatrix(source, intermediate!, matrix, bounds);
            else ApplySpatialFilter(source, intermediate!, filter);
            (source, intermediate) = (intermediate!, source);
        }
        return source;
    }

    private void CopySurface(Texture2D? input, Rectangle source, Rectangle destination, BlendState blend,
        DepthStencilState stencil, RmlClip? clip, Color? color = null, Effect? effect = null, SamplerState? sampling = null)
    {
        // Clip the copy quad and its UVs together. A pixel-aligned copy needs no hardware scissor state.
        var quad = ResolveClip(clip, destination);
        if (quad.IsEmpty) return;
        float width = input?.Width ?? source.Width, height = input?.Height ?? source.Height;
        float uScale = source.Width / (float)destination.Width;
        float vScale = source.Height / (float)destination.Height;
        float u0 = (source.Left + (quad.Left - destination.Left) * uScale) / width;
        float v0 = (source.Top + (quad.Top - destination.Top) * vScale) / height;
        float u1 = (source.Left + (quad.Right - destination.Left) * uScale) / width;
        float v1 = (source.Top + (quad.Bottom - destination.Top) * vScale) / height;
        Color tint = color ?? Color.White;
        var a = new VertexPositionColorTexture(new(quad.Left, quad.Top, 0), tint, new(u0, v0));
        var b = new VertexPositionColorTexture(new(quad.Right, quad.Top, 0), tint, new(u1, v0));
        var c = new VertexPositionColorTexture(new(quad.Right, quad.Bottom, 0), tint, new(u1, v1));
        var d = new VertexPositionColorTexture(new(quad.Left, quad.Bottom, 0), tint, new(u0, v1));
        DrawTriangles([a, b, c, a, c, d], input, stencil, blend, Matrix.Identity, null, sampling ?? SamplerState.PointClamp, effect);
    }

    private RenderTarget2D CreateTarget(int width, int height, bool stencil = false) =>
        new(_device, width, height, false, SurfaceFormat.Color, stencil ? DepthFormat.Depth24Stencil8 : DepthFormat.None,
            0, RenderTargetUsage.PreserveContents);

    private void ClearTarget()
    {
        var blendFactor = _device.BlendFactor;
        try { _device.Clear(ClearOptions.Target, Color.Transparent, 1, 0); }
        finally { _device.BlendFactor = blendFactor; }
    }

    private TargetState CaptureTarget() => new(_layers.Count == 0 ? RequireBaseTarget() : _layers[^1].Target,
        _device.Viewport, _device.ScissorRectangle);

    private RenderTarget2D RequireBaseTarget()
    {
        if (_device.RenderTargetCount != 1) throw InvalidBaseTarget();
        _device.GetRenderTargets(_baseBinding);
        var binding = _baseBinding[0];
        _baseBinding[0] = default;
        if (binding.RenderTarget is not RenderTarget2D target ||
            target.RenderTargetUsage != RenderTargetUsage.PreserveContents || target.Format != SurfaceFormat.Color ||
            target.MultiSampleCount != 0 || _device.Viewport.Bounds != target.Bounds ||
            (_stencilClipMask && target.DepthStencilFormat != DepthFormat.Depth24Stencil8))
            throw InvalidBaseTarget();
        return target;
    }

    private static InvalidOperationException InvalidBaseTarget() => new("MonoGame layers require a single preserved, non-multisampled Color render target with a full-target viewport. A Depth24Stencil8 attachment is required when stencil clip masks are enabled.");

    private RenderTarget2D FindLayer(nuint handle, string parameter)
    {
        if (handle == 0) return _baseTarget ?? RequireBaseTarget();
        foreach (var layer in _layers)
            if (layer.Handle == handle) return layer.Target;
        throw new ArgumentOutOfRangeException(parameter, "The layer handle is no longer active.");
    }

    private void BindTarget(RenderTarget2D target)
    {
        _device.SetRenderTarget(target);
        _maskDirty = _maskGeometry.Count != 0;
    }

    private void RestoreTarget(TargetState state)
    {
        BindTarget(state.Target);
        _device.Viewport = state.Viewport;
        _device.ScissorRectangle = state.Scissor;
    }

    private void DisposeLayers()
    {
        while (_layers.Count != 0) PopLayer();
        foreach (var filter in _filters.Values) filter.Mask?.Dispose();
        _filters.Clear();
        _maskGeometry.Clear();
        _multiplyDestination.Dispose();
        _colorMatrixEffect?.Dispose();
        _spatialFilterEffect?.Dispose();
    }
}
