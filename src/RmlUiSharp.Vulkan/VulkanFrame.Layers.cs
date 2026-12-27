using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Vulkan;
using static RmlUiSharp.Vulkan.VulkanRenderer;

namespace RmlUiSharp.Vulkan;

public sealed partial class VulkanFrame
{
    // One pool per fence slot. A popped layer may be reused later in command order.
    private readonly List<LayerImage> _poolImages = [];
    private readonly Stack<LayerImage> _available = [];
    private readonly List<LayerImage> _layers = [];
    private readonly Dictionary<LayerImage, VkFramebuffer> _framebuffers = [];
    private readonly HashSet<LayerImage> _snapshots = [];
    private readonly List<(nuint Handle, bool Mask)> _published = [];
    private LayerImage? _stencil;
    private Batch _present;

    private void ResetLayers(bool dispose = false)
    {
        _present = default;
        _layerDescriptors.Clear();
        foreach (var framebuffer in _framebuffers.Values) Api.vkDestroyFramebuffer(framebuffer);
        _framebuffers.Clear();
        foreach (var image in _snapshots) image.Dispose();
        _snapshots.Clear();
        _layers.Clear();
        _available.Clear();
        if (dispose || (_poolImages.Count > 0 && !_poolImages[0].Extent.Equals(_size)) ||
            (_stencil is not null && !_stencil.Extent.Equals(_size)))
        {
            foreach (var image in _poolImages) image.Dispose();
            _poolImages.Clear();
            _stencil?.Dispose();
            _stencil = null;
        }
        else
        {
            foreach (var image in _poolImages) _available.Push(image);
        }
    }

    private LayerImage Rent()
    {
        if (_available.TryPop(out var image)) return image;
        image = new(_owner, _size);
        _poolImages.Add(image);
        return image;
    }

    private void EnsureRoot()
    {
        if (_layers.Count > 0) return;
        _owner.EnsureLayerPipelines();
        if (_owner.LayerStencilFormat != VkFormat.Undefined)
            _stencil ??= new(_owner, _size, _owner.LayerStencilFormat);
        _layers.Add(Rent());
    }

    private void FinishCapture()
    {
        if (_layers.Count > 1) throw new InvalidOperationException("Pop all Vulkan layers before completing capture.");
        if (_layers.Count == 1) _present = Quad(_layers[0], null, Region(null));
    }

    internal nuint Push()
    {
        EnsureRoot();
        var image = Rent();
        _layers.Add(image);
        _draws.Add(new() { Target = image, Clear = true });
        return (nuint)(_layers.Count - 1);
    }

    internal void Pop()
    {
        if (_layers.Count < 2) throw new InvalidOperationException("There is no Vulkan layer to pop.");
        _available.Push(_layers[^1]);
        _layers.RemoveAt(_layers.Count - 1);
    }

    // Snapshot ownership is shared between the public handle and every in-flight frame
    // recording an access, including the producer. The host submits producers first.
    private void RetainSnapshot(LayerImage image)
    {
        if (_snapshots.Add(image)) image.Retain();
    }

    internal LayerImage? Save(nuint handle, RmlClip? crop)
    {
        var region = Region(crop);
        if (region.extent.width == 0) return null;
        EnsureRoot();
        var image = new LayerImage(_owner, region.extent);
        try
        {
            RetainSnapshot(image);
            _draws.Add(Quad(_layers[^1], image, new(0, 0, region.extent.width, region.extent.height),
                crop: region) with { Clear = true, Replace = true });
            _published.Add((handle, crop is null));
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    private void RollbackSnapshots()
    {
        foreach (var (handle, mask) in _published)
        {
            if (mask) _owner.ReleaseFilter(handle);
            else _owner.ReleaseTexture(handle);
        }
        _published.Clear();
    }

    internal void Composite(nuint source, nuint destination, RmlBlendMode mode, ReadOnlySpan<nuint> filters,
        RmlClip? clip, bool clipMask)
    {
        EnsureRoot();
        if (source >= (nuint)_layers.Count) throw new ArgumentOutOfRangeException(nameof(source));
        if (destination >= (nuint)_layers.Count) throw new ArgumentOutOfRangeException(nameof(destination));
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        if (clipMask && _stencilReference == 0) throw new InvalidOperationException("Set a clip mask before compositing.");
        foreach (var id in filters)
            if (!_owner.Filters.ContainsKey(id)) throw new ArgumentException("Unknown filter handle.", nameof(filters));

        var region = Region(clip);
        if (region.extent.width == 0) return;
        var origin = _layers[(int)source];
        var target = _layers[(int)destination];
        var input = origin;
        foreach (var id in filters)
        {
            var next = ApplyFilter(input, _owner.Filters[id], region);
            if (input != origin && input != next) _available.Push(input);
            input = next;
        }
        // Never sample the attachment being written, even for an unfiltered self-composite.
        if (input == target) input = Pass(input, region, default);
        _draws.Add(Quad(input, target, region) with
        {
            Replace = mode == RmlBlendMode.Replace, ClipMask = clipMask, StencilReference = _stencilReference
        });
        if (input != origin) _available.Push(input);
    }

    private LayerImage ApplyFilter(LayerImage source, LayerFilter filter, VkRect2D region)
    {
        if (filter.Op == FilterOp.Mask) RetainSnapshot(filter.Mask!);
        if (filter.Op is not (FilterOp.BlurX or FilterOp.DropShadow))
            return Pass(source, region, filter, filter.Mask);

        var blurred = source;
        if (filter.Parameters.Sigma > 0)
        {
            var horizontal = Pass(source, region, filter with { Op = FilterOp.BlurX });
            blurred = Pass(horizontal, region, filter with { Op = FilterOp.BlurY });
            _available.Push(horizontal);
        }
        if (filter.Op == FilterOp.BlurX) return blurred;
        var result = Pass(source, region, filter, blurred);
        if (blurred != source) _available.Push(blurred);
        return result;
    }

    private LayerImage Pass(LayerImage input, VkRect2D region, LayerFilter filter, LayerImage? auxiliary = null)
    {
        var output = Rent();
        _draws.Add(Quad(input, output, region, filter, auxiliary) with { Clear = true, Replace = true });
        return output;
    }

    private VkRect2D Region(RmlClip? clip)
    {
        if (clip is not { } c) return new(0, 0, _size.width, _size.height);
        int left = Math.Max(0, c.X), top = Math.Max(0, c.Y);
        var right = Math.Min((long)c.X + c.Width, _size.width);
        var bottom = Math.Min((long)c.Y + c.Height, _size.height);
        if (right <= left || bottom <= top) return default;
        return new(left, top, (uint)(right - left), (uint)(bottom - top));
    }

    private Batch Quad(LayerImage source, LayerImage? target, VkRect2D region, LayerFilter filter = default,
        LayerImage? auxiliary = null, VkRect2D? crop = null)
    {
        _layerDescriptors.TryAdd(source, default);
        if (auxiliary is not null) _layerDescriptors.TryAdd(auxiliary, default);
        var min = Vector2.Zero;
        var max = Vector2.One;
        if (crop is { } area)
        {
            var size = new Vector2(source.Extent.width, source.Extent.height);
            min = new Vector2(area.offset.x, area.offset.y) / size;
            max = min + new Vector2(area.extent.width, area.extent.height) / size;
        }
        RmlColor white = new(255, 255, 255);
        ReadOnlySpan<RmlVertex> vertices =
        [
            new(new(-1, -1), white, min), new(new(1, -1), white, new(max.X, min.Y)),
            new(new(1, 1), white, max), new(new(-1, 1), white, new(min.X, max.Y))
        ];
        ReadOnlySpan<int> indices = [0, 1, 2, 0, 2, 3];
        var vertex = Append(MemoryMarshal.AsBytes(vertices));
        var index = Append(MemoryMarshal.AsBytes(indices));
        var block = AppendUniform(out var uniform);
        var identity = Matrix4x4.Identity;
        MemoryMarshal.Write(block, in identity);
        if (filter.Op != FilterOp.Copy)
        {
            var (control, color) = LayerEffects.Constants(filter.Op, filter.Parameters);
            var bounds = new Vector4(region.offset.x, region.offset.y, region.offset.x + region.extent.width,
                region.offset.y + region.extent.height);
            MemoryMarshal.Write(block[80..], in control);
            MemoryMarshal.Write(block[96..], in color);
            MemoryMarshal.Write(block[112..], in bounds);
        }
        return new(vertex, index, 6, uniform, 0, false, false, false, 0, null, region)
        {
            Target = target, Source = source, Auxiliary = auxiliary, Filter = filter.Op != FilterOp.Copy
        };
    }
}
