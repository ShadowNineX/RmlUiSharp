using System.Numerics;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp;

public sealed partial class SkiaRenderer
{
    private sealed class CompiledFilter : IDisposable
    {
        public float Opacity = 1;
        public SKColorFilter? Color;
        public SKImageFilter? Image;
        public SKImage? Mask;
        public void Dispose() { Color?.Dispose(); Image?.Dispose(); Mask?.Dispose(); }
    }

    private readonly Dictionary<nuint, CompiledFilter> _filters = [];
    private nuint _nextFilter;

    /// <inheritdoc />
    public nuint PushLayer()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var bounds = Canvas.DeviceClipBounds;
        if (bounds.Right <= 0 || bounds.Bottom <= 0) throw new InvalidOperationException("The canvas has no drawable bounds.");
        var surface = SKSurface.Create(new SKImageInfo(bounds.Right, bounds.Bottom, SKColorType.Rgba8888, SKAlphaType.Premul))
            ?? throw new InvalidOperationException("Could not create an offscreen layer.");
        try
        {
            surface.Canvas.Clear(SKColors.Transparent);
            surface.Canvas.SetMatrix(Canvas.TotalMatrix);
            _layers.Add(surface);
            return (nuint)_layers.Count;
        }
        catch { surface.Dispose(); throw; }
    }

    private SKCanvas LayerCanvas(nuint handle)
    {
        if (handle == 0) return Canvas;
        if (handle > (nuint)_layers.Count) throw new ArgumentOutOfRangeException(nameof(handle));
        return _layers[checked((int)handle - 1)].Canvas;
    }

    private SKImage SnapshotLayer(nuint handle)
    {
        if (handle == 0)
        {
            var image = _snapshot?.Invoke() ?? Canvas.Surface?.Snapshot();
            return image ?? throw new InvalidOperationException("This canvas cannot be snapshotted. Supply the snapshot callback when constructing the renderer.");
        }
        if (handle > (nuint)_layers.Count) throw new ArgumentOutOfRangeException(nameof(handle));
        return _layers[checked((int)handle - 1)].Snapshot();
    }

    /// <inheritdoc />
    public void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filters)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!Enum.IsDefined(blendMode)) throw new ArgumentOutOfRangeException(nameof(blendMode));
        var target = LayerCanvas(destination);
        foreach (var handle in filters)
            if (!_filters.ContainsKey(handle)) throw new ArgumentException("Unknown filter handle.", nameof(filters));
        using var snapshot = SnapshotLayer(source);
        SKImage? filtered = null;
        try
        {
            var input = snapshot;
            if (filters.Length > 0 && _clip is { } sourceClip)
            {
                using var clipped = SKSurface.Create(new SKImageInfo(input.Width, input.Height, SKColorType.Rgba8888, SKAlphaType.Premul))
                    ?? throw new InvalidOperationException("Could not create a clipped filter surface.");
                clipped.Canvas.Clear(SKColors.Transparent);
                clipped.Canvas.ClipRect(new SKRect(sourceClip.X, sourceClip.Y, sourceClip.X + sourceClip.Width, sourceClip.Y + sourceClip.Height));
                clipped.Canvas.DrawImage(input, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), null);
                filtered = clipped.Snapshot();
                input = filtered;
            }
            foreach (var handle in filters)
            {
                var filter = _filters[handle];
                using var surface = SKSurface.Create(new SKImageInfo(input.Width, input.Height, SKColorType.Rgba8888, SKAlphaType.Premul))
                    ?? throw new InvalidOperationException("Could not create a filter surface.");
                surface.Canvas.Clear(SKColors.Transparent);
                using (var paint = new SKPaint { BlendMode = SKBlendMode.Src, Color = new SKColor(255, 255, 255, (byte)Math.Clamp((int)MathF.Round(filter.Opacity * 255), 0, 255)), ColorFilter = filter.Color, ImageFilter = filter.Image })
                    surface.Canvas.DrawImage(input, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), paint);
                if (filter.Mask is not null)
                {
                    using var maskPaint = new SKPaint { BlendMode = SKBlendMode.DstIn };
                    surface.Canvas.DrawImage(filter.Mask, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), maskPaint);
                }
                var next = surface.Snapshot();
                filtered?.Dispose();
                filtered = next;
                input = next;
            }
            int save = target.Save();
            try
            {
                if (_clip is { } clip) target.ClipRect(new SKRect(clip.X, clip.Y, clip.X + clip.Width, clip.Y + clip.Height));
                ApplyClipMask(target);
                target.ResetMatrix();
                using var paint = new SKPaint { BlendMode = blendMode == RmlBlendMode.Replace ? SKBlendMode.Src : SKBlendMode.SrcOver };
                target.DrawImage(input, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), paint);
            }
            finally { target.RestoreToCount(save); }
        }
        finally { filtered?.Dispose(); }
    }

    /// <inheritdoc />
    public void PopLayer()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_layers.Count == 0) throw new InvalidOperationException("There is no layer to pop.");
        var last = _layers[^1]; _layers.RemoveAt(_layers.Count - 1); last.Dispose();
    }

    /// <inheritdoc />
    public nuint SaveLayerAsTexture()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_clip is not { } clip || clip.Width <= 0 || clip.Height <= 0) return 0;
        using var image = SnapshotLayer((nuint)_layers.Count);
        long right = (long)clip.X + clip.Width, bottom = (long)clip.Y + clip.Height;
        if (clip.X < 0 || clip.Y < 0 || right > image.Width || bottom > image.Height) return 0;
        var subset = image.Subset(new SKRectI(clip.X, clip.Y, (int)right, (int)bottom));
        return subset is null ? 0 : Store(subset);
    }

    /// <inheritdoc />
    public nuint SaveLayerAsMaskImage()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var filter = new CompiledFilter { Mask = SnapshotLayer((nuint)_layers.Count) };
        return StoreFilter(filter);
    }

    private nuint StoreFilter(CompiledFilter filter)
    {
        try
        {
            var handle = checked(++_nextFilter);
            _filters.Add(handle, filter);
            return handle;
        }
        catch { filter.Dispose(); throw; }
    }

    /// <inheritdoc />
    public nuint CompileFilter(string name, RmlFilterParameters parameters)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(name);
        float value = parameters.Value;
        if (!float.IsFinite(value) || !float.IsFinite(parameters.Sigma) || parameters.Sigma < 0 ||
            !float.IsFinite(parameters.Offset.X) || !float.IsFinite(parameters.Offset.Y)) return 0;
        var filter = new CompiledFilter();
        switch (name)
        {
            case "opacity": filter.Opacity = Math.Clamp(value, 0, 1); break;
            case "blur": filter.Image = SKImageFilter.CreateBlur(parameters.Sigma, parameters.Sigma); break;
            case "drop-shadow":
                var color = parameters.Color;
                filter.Image = SKImageFilter.CreateDropShadow(parameters.Offset.X, parameters.Offset.Y, parameters.Sigma, parameters.Sigma,
                    new SKColor(color.Red, color.Green, color.Blue, color.Alpha));
                break;
            default:
                var matrix = ColorMatrix(name, value);
                if (matrix is null) return 0;
                filter.Color = SKColorFilter.CreateColorMatrix(matrix);
                break;
        }
        return StoreFilter(filter);
    }

    private static float[]? ColorMatrix(string name, float value)
    {
        float[] matrix = [1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0];
        switch (name)
        {
            case "brightness": matrix[0] = matrix[6] = matrix[12] = value; break;
            case "contrast": matrix[0] = matrix[6] = matrix[12] = value; matrix[4] = matrix[9] = matrix[14] = (1 - value) * .5f; break;
            case "invert": value = Math.Clamp(value, 0, 1); matrix[0] = matrix[6] = matrix[12] = 1 - 2 * value; matrix[4] = matrix[9] = matrix[14] = value; break;
            case "grayscale":
                matrix[0] = .2126f * value + 1 - value; matrix[1] = .7152f * value; matrix[2] = .0722f * value;
                matrix[5] = .2126f * value; matrix[6] = .7152f * value + 1 - value; matrix[7] = .0722f * value;
                matrix[10] = .2126f * value; matrix[11] = .7152f * value; matrix[12] = .0722f * value + 1 - value; break;
            case "sepia":
                matrix[0] = .393f * value + 1 - value; matrix[1] = .769f * value; matrix[2] = .189f * value;
                matrix[5] = .349f * value; matrix[6] = .686f * value + 1 - value; matrix[7] = .168f * value;
                matrix[10] = .272f * value; matrix[11] = .534f * value; matrix[12] = .131f * value + 1 - value; break;
            case "saturate":
                matrix[0] = .213f + .787f * value; matrix[1] = .715f - .715f * value; matrix[2] = .072f - .072f * value;
                matrix[5] = .213f - .213f * value; matrix[6] = .715f + .285f * value; matrix[7] = .072f - .072f * value;
                matrix[10] = .213f - .213f * value; matrix[11] = .715f - .715f * value; matrix[12] = .072f + .928f * value; break;
            case "hue-rotate":
                float c = MathF.Cos(value), s = MathF.Sin(value);
                matrix[0] = .213f + .787f*c - .213f*s; matrix[1] = .715f - .715f*c - .715f*s; matrix[2] = .072f - .072f*c + .928f*s;
                matrix[5] = .213f - .213f*c + .143f*s; matrix[6] = .715f + .285f*c + .140f*s; matrix[7] = .072f - .072f*c - .283f*s;
                matrix[10] = .213f - .213f*c - .787f*s; matrix[11] = .715f - .715f*c + .715f*s; matrix[12] = .072f + .928f*c + .072f*s; break;
            default: return null;
        }
        return matrix;
    }

    /// <inheritdoc />
    public void ReleaseFilter(nuint filter)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_filters.Remove(filter, out var item)) item.Dispose();
    }
}
