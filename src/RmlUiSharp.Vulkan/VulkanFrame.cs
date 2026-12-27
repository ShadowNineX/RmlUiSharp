using System.Buffers;
using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Vulkan;
using static RmlUiSharp.Vulkan.VulkanRenderer;

namespace RmlUiSharp.Vulkan;

/// <summary>One set of Vulkan resources for a host frame in flight. Reuse or dispose only after its fence signals.</summary>
public sealed unsafe partial class VulkanFrame : IDisposable
{
    private const int UniformSize = 432;
    private readonly VulkanRenderer _owner;
    private VkDeviceApi Api => _owner.Api;
    private readonly ArrayBufferWriter<byte> _data = new();
    private readonly List<Batch> _draws = [];
    private readonly Dictionary<nuint, Image> _images = [];
    private readonly Dictionary<nuint, VulkanImageData> _needed = [];
    private readonly Dictionary<nuint, VkDescriptorSet> _descriptors = [];
    private readonly List<(Image Image, uint Offset)> _uploads = [];
    private VkBuffer _buffer;
    private VkDeviceMemory _memory;
    private ulong _capacity;
    private VkDescriptorPool _pool;
    private VkDescriptorSet _uniform;
    private VkCommandBuffer _command;
    private VkExtent2D _size;
    private Matrix4x4 _projection;
    private uint _stencilReference;
    private bool _disposed;

    private readonly record struct Batch(uint Vertices, uint Indices, uint Count, uint Uniform, nuint Texture,
        bool Gradient, bool Creation, bool ClipMask, uint StencilReference, RmlClipMaskOperation? MaskOperation, VkRect2D Clip)
    {
        public LayerImage? Target { get; init; }
        public LayerImage? Source { get; init; }
        public LayerImage? Auxiliary { get; init; }
        public bool Clear { get; init; }
        public bool Replace { get; init; }
        public bool Filter { get; init; }
    }

    internal VulkanFrame(VulkanRenderer owner) => _owner = owner;

    /// <summary>Capture UI draws and record texture transfers and offscreen layers outside the host render pass.</summary>
    /// <param name="commandBuffer">Recording primary graphics command buffer.</param>
    /// <param name="width">Framebuffer width in pixels.</param>
    /// <param name="height">Framebuffer height in pixels.</param>
    /// <param name="render">Call Render on the context or contexts using this renderer.</param>
    /// <remarks>Wait for this slot's previous submission to complete first. Discard the slot if the new commands are abandoned.</remarks>
    public void Prepare(VkCommandBuffer commandBuffer, int width, int height, Action render)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(render);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (commandBuffer.IsNull) throw new ArgumentException("Expected a recording command buffer.", nameof(commandBuffer));
        if (_owner.Active is not null) throw new InvalidOperationException("Another frame is being captured.");

        _command = default;
        _size = new((uint)width, (uint)height);
        // Positive-height Vulkan viewport maps NDC -1 to the top of the framebuffer.
        _projection = new(2f / width, 0, 0, 0, 0, 2f / height, 0, 0, 0, 0, 0, 0, -1, -1, 0, 1);
        _draws.Clear();
        _stencilReference = 0;
        _data.ResetWrittenCount();
        _needed.Clear();
        _uploads.Clear();
        _descriptors.Clear();
        Api.vkDestroyDescriptorPool(_pool);
        _pool = default;
        ResetLayers();
        foreach (var (handle, image) in _images)
            if (!_owner.Images.ContainsKey(handle))
            {
                _images.Remove(handle);
                image.Dispose();
            }

        try
        {
            _owner.Active = this;
            try { render(); }
            finally { _owner.Active = null; }
            FinishCapture();
            if (_draws.Count > 0 || _layers.Count > 0)
            {
                foreach (var (handle, data) in _needed)
                {
                    if (_images.ContainsKey(handle)) continue;
                    var offset = Append(data.Pixels.Span);
                    var image = new Image(_owner, data.Width, data.Height);
                    _images.Add(handle, image);
                    _uploads.Add((image, offset));
                }
                WriteBuffer();
                WriteDescriptors();
                foreach (var (image, offset) in _uploads)
                    image.RecordUpload(commandBuffer, _buffer, offset);
                if (_layers.Count > 0) RecordLayers(commandBuffer);
            }
            _command = commandBuffer;
            _published.Clear();
        }
        catch
        {
            // A failed recording cannot be submitted. Invalidate newly allocated handles.
            RollbackSnapshots();
            foreach (var image in _images.Values) image.Dispose();
            _images.Clear();
            throw;
        }
    }

    private uint Append(ReadOnlySpan<byte> bytes)
    {
        var offset = (uint)_data.WrittenCount;
        _data.Write(bytes);
        return offset;
    }

    internal void Capture(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
        Vector2 translation, nuint texture, RmlClip? clip, Matrix4x4 transform, GradientData? gradient = null,
        bool clipMask = false, RmlClipMaskOperation? maskOperation = null, uint maskReference = 0, Vector3? creation = null)
    {
        if (indices.IsEmpty && maskOperation is null) return;
        if (indices.Length % 3 != 0) throw new ArgumentException("Expected triangles.", nameof(indices));
        foreach (var i in indices)
            if ((uint)i >= (uint)vertices.Length) throw new ArgumentOutOfRangeException(nameof(indices));
        if (clipMask && _stencilReference == 0) throw new InvalidOperationException("Set a clip mask in this frame before drawing with it enabled.");

        var region = Region(clip);
        if (region.extent.width == 0) return;
        LayerImage? saved = null;
        if (texture != 0)
        {
            if (_owner.Images.TryGetValue(texture, out var image)) _needed[texture] = image;
            else if (_owner.SavedTextures.TryGetValue(texture, out saved))
            {
                RetainSnapshot(saved);
                _layerDescriptors.TryAdd(saved, default);
            }
            else throw new ArgumentException("Unknown texture handle.", nameof(texture));
        }

        var vertex = Append(MemoryMarshal.AsBytes(vertices));
        var index = Append(MemoryMarshal.AsBytes(indices));
        var block = AppendUniform(out var uniform);
        var matrix = transform * _projection;
        MemoryMarshal.Write(block, in matrix);
        MemoryMarshal.Write(block[64..], in translation);
        if (gradient is not null)
        {
            var control = new Vector4(gradient.Function, gradient.Stops.Length, 0, 0);
            var data = new Vector4(gradient.Point.X, gradient.Point.Y, gradient.Vector.X, gradient.Vector.Y);
            MemoryMarshal.Write(block[80..], in control);
            MemoryMarshal.Write(block[96..], in data);
            for (int i = 0; i < gradient.Stops.Length; i++)
            {
                var stop = gradient.Stops[i];
                var position = stop.Position;
                var color = new Vector4(stop.Color.Red / 255f, stop.Color.Green / 255f, stop.Color.Blue / 255f, stop.Color.Alpha / 255f);
                MemoryMarshal.Write(block[(112 + i * 4)..], in position);
                MemoryMarshal.Write(block[(176 + i * 16)..], in color);
            }
        }
        if (creation is { } creationData)
        {
            var control = new Vector4(creationData, 0);
            MemoryMarshal.Write(block[80..], in control);
        }
        _draws.Add(new(vertex, index, (uint)indices.Length, uniform, texture, gradient is not null,
            creation is not null, clipMask, maskOperation is null ? _stencilReference : maskReference, maskOperation, region)
        {
            Target = _layers.Count == 0 ? null : _layers[^1], Source = saved
        });
    }

    private Span<byte> AppendUniform(out uint uniform)
    {
        var padding = (-_data.WrittenCount) & (_owner.Alignment - 1);
        _data.GetSpan(padding)[..padding].Clear();
        _data.Advance(padding);
        uniform = (uint)_data.WrittenCount;
        var block = _data.GetSpan(UniformSize)[..UniformSize];
        block.Clear();
        _data.Advance(UniformSize);
        return block;
    }

    internal void CaptureMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
        Vector2 translation, RmlClip? clip, Matrix4x4 transform)
    {
        if (!Enum.IsDefined(operation)) throw new ArgumentOutOfRangeException(nameof(operation));
        if (indices.Length % 3 != 0) throw new ArgumentException("Expected triangles.", nameof(indices));
        foreach (var index in indices)
            if ((uint)index >= (uint)vertices.Length) throw new ArgumentOutOfRangeException(nameof(indices));
        if (operation == RmlClipMaskOperation.Intersect && _stencilReference == 0)
            throw new InvalidOperationException("Set a clip mask before intersecting it.");
        if (operation == RmlClipMaskOperation.Intersect && _stencilReference == byte.MaxValue)
            throw new InvalidOperationException("The 8-bit stencil mask cannot represent another intersection.");
        // Intersect compares against the old level. Once a sample increments, overlapping
        // triangles in this operation fail that comparison and leave the sample alone.
        var writeReference = operation switch
        {
            RmlClipMaskOperation.Intersect => _stencilReference,
            RmlClipMaskOperation.Set => 1u,
            _ => 0u
        };
        Capture(vertices, indices, translation, 0, clip, transform, maskOperation: operation, maskReference: writeReference);
        _stencilReference = operation == RmlClipMaskOperation.Intersect ? _stencilReference + 1 : 1;
    }

    /// <summary>Record UI draws inside the host's compatible render pass on the command buffer passed to Prepare.</summary>
    /// <remarks>The UI changes graphics state. Rebind the host pipeline, descriptors, scissor and viewport for subsequent drawing.</remarks>
    public void RecordDraws()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_command.IsNull) throw new InvalidOperationException("Prepare the frame before recording draws.");
        if (_draws.Count == 0 && _layers.Count == 0) return;
        SetViewport(_command, _size);
        if (_layers.Count > 0) RecordBatch(_command, _owner.HostPipelines, _present);
        else foreach (var batch in _draws) RecordBatch(_command, _owner.HostPipelines, batch);
    }

    private void SetViewport(VkCommandBuffer command, VkExtent2D extent)
    {
        var viewport = new VkViewport(0, 0, extent.width, extent.height, 0, 1);
        Api.vkCmdSetViewport(command, 0, 1, &viewport);
    }

    private void RecordLayers(VkCommandBuffer command)
    {
        if (_stencil is not null)
        {
            VkImageMemoryBarrier barrier = new()
            {
                srcQueueFamilyIndex = uint.MaxValue, dstQueueFamilyIndex = uint.MaxValue, image = _stencil.Handle,
                subresourceRange = new(VkImageAspectFlags.Depth | VkImageAspectFlags.Stencil, 0, 1, 0, 1),
                newLayout = VkImageLayout.DepthStencilAttachmentOptimal,
                dstAccessMask = VkAccessFlags.DepthStencilAttachmentRead | VkAccessFlags.DepthStencilAttachmentWrite
            };
            Api.vkCmdPipelineBarrier(command, VkPipelineStageFlags.TopOfPipe,
                VkPipelineStageFlags.EarlyFragmentTests | VkPipelineStageFlags.LateFragmentTests, 0, 0, null, 0, null, 1, &barrier);
        }
        var current = _layers[0];
        BeginLayer(command, current, clear: true);
        if (_stencil is not null)
        {
            VkClearAttachment attachment = new() { aspectMask = VkImageAspectFlags.Stencil };
            VkClearRect clear = new() { rect = Region(null), layerCount = 1 };
            Api.vkCmdClearAttachments(command, 1, &attachment, 1, &clear);
        }
        foreach (var batch in _draws)
        {
            var target = batch.Target ?? _layers[0];
            if (target != current || batch.Clear)
            {
                Api.vkCmdEndRenderPass(command);
                BeginLayer(command, target, batch.Clear);
                current = target;
            }
            RecordBatch(command, _owner.LayerPipelines, batch);
        }
        Api.vkCmdEndRenderPass(command);
    }

    private void BeginLayer(VkCommandBuffer command, LayerImage image, bool clear)
    {
        if (!_framebuffers.TryGetValue(image, out var framebuffer))
        {
            framebuffer = image.CreateFramebuffer(_owner.LayerClearPass, _stencil);
            _framebuffers.Add(image, framebuffer);
        }
        VkClearValue transparent = default;
        VkRenderPassBeginInfo begin = new()
        {
            renderPass = clear ? _owner.LayerClearPass : _owner.LayerLoadPass,
            framebuffer = framebuffer, renderArea = new(0, 0, image.Extent.width, image.Extent.height),
            clearValueCount = 1, pClearValues = &transparent
        };
        Api.vkCmdBeginRenderPass(command, &begin, VkSubpassContents.Inline);
        SetViewport(command, image.Extent);
    }

    private void RecordBatch(VkCommandBuffer command, PipelineGroup pipelines, in Batch batch)
    {
        if (batch.MaskOperation is RmlClipMaskOperation.Set or RmlClipMaskOperation.SetInverse)
        {
            VkClearAttachment attachment = new()
            {
                aspectMask = VkImageAspectFlags.Stencil,
                clearValue = new VkClearValue(0, batch.MaskOperation == RmlClipMaskOperation.SetInverse ? 1u : 0u)
            };
            VkClearRect clear = new() { rect = batch.Clip, layerCount = 1 };
            Api.vkCmdClearAttachments(command, 1, &attachment, 1, &clear);
        }
        if (batch.Count == 0) return;
        bool textured = batch.Texture != 0 || batch.Source is not null;
        var pipeline = batch.MaskOperation is { } operation
            ? operation == RmlClipMaskOperation.Intersect ? pipelines.MaskIncrement : pipelines.MaskReplace
            : batch.Filter ? pipelines.Filter
            : batch.Replace ? batch.ClipMask ? pipelines.ReplaceClipped : pipelines.Replace
            : batch.ClipMask ? batch.Creation ? pipelines.CreationClipped : batch.Gradient ? pipelines.GradientClipped : textured ? pipelines.TexturedClipped : pipelines.SolidClipped
            : batch.Creation ? pipelines.Creation : batch.Gradient ? pipelines.Gradient : textured ? pipelines.Textured : pipelines.Solid;
        Api.vkCmdBindPipeline(command, VkPipelineBindPoint.Graphics, pipeline);
        if (batch.ClipMask || batch.MaskOperation is not null)
            Api.vkCmdSetStencilReference(command, VkStencilFaceFlags.FrontAndBack, batch.StencilReference);
        VkDescriptorSet* sets = stackalloc VkDescriptorSet[3];
        sets[0] = _uniform;
        if (batch.Source is { } source) sets[1] = _layerDescriptors[source];
        else if (textured) sets[1] = _descriptors[batch.Texture];
        if (batch.Filter) sets[2] = batch.Auxiliary is { } auxiliary ? _layerDescriptors[auxiliary] : sets[1];
        uint offset = batch.Uniform;
        Api.vkCmdBindDescriptorSets(command, VkPipelineBindPoint.Graphics, _owner.Layout, 0,
            batch.Filter ? 3u : textured ? 2u : 1u, sets, 1, &offset);
        var clip = batch.Clip;
        Api.vkCmdSetScissor(command, 0, 1, &clip);
        var buffer = _buffer;
        ulong vertices = batch.Vertices;
        Api.vkCmdBindVertexBuffers(command, 0, 1, &buffer, &vertices);
        Api.vkCmdBindIndexBuffer(command, buffer, batch.Indices, VkIndexType.Uint32);
        Api.vkCmdDrawIndexed(command, batch.Count, 1, 0, 0, 0);
    }

    /// <summary>Release slot resources after GPU completion or after discarding all its unsubmitted commands.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        if (_owner.Active == this) throw new InvalidOperationException("Cannot dispose during capture.");
        _disposed = true;
        Api.vkDestroyDescriptorPool(_pool);
        ResetLayers(dispose: true);
        foreach (var image in _images.Values) image.Dispose();
        Api.vkDestroyBuffer(_buffer);
        Api.vkFreeMemory(_memory);
        _owner.Retire();
    }
}
