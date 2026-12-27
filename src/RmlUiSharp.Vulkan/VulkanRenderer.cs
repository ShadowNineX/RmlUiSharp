using System.Numerics;
using System.Runtime.CompilerServices;
using Vortice.Vulkan;
using static Vortice.Vulkan.Vulkan;

namespace RmlUiSharp.Vulkan;

/// <summary>Pixels returned by a host image loader. Supply tightly packed premultiplied RGBA8 data.</summary>
/// <param name="Width">Image width in pixels.</param>
/// <param name="Height">Image height in pixels.</param>
/// <param name="Pixels">The renderer copies these bytes during loading.</param>
public readonly record struct VulkanImageData(int Width, int Height, ReadOnlyMemory<byte> Pixels);

/// <summary>Renders into a host-owned Vulkan graphics render pass. Never submits work or waits on the queue.</summary>
/// <remarks>Use on the RmlUi thread. Retire all frames before disposing this renderer and its device.</remarks>
public sealed unsafe partial class VulkanRenderer : IRmlRenderer, IDisposable
{
    internal readonly VkDeviceApi Api;
    private readonly VkPhysicalDeviceMemoryProperties _memory;
    internal readonly int Alignment;
    internal VkDescriptorSetLayout UniformLayout, ImageLayout;
    internal VkPipelineLayout Layout;
    internal VkPipeline Solid, Textured;
    internal VkSampler Sampler;

    internal readonly Dictionary<nuint, VulkanImageData> Images = [];
    private readonly Func<string, VulkanImageData?>? _loader;
    private nuint _next;
    private int _frames;
    private bool _disposed;
    internal VulkanFrame? Active;
    private RmlClip? _clip;
    private Matrix4x4 _transform = Matrix4x4.Identity;

    /// <summary>Creates UI pipelines for a compatible render pass with one color attachment.</summary>
    /// <param name="instance">An existing Vulkan instance. Initialize the Vortice loader before use.</param>
    /// <param name="physicalDevice">The physical device selected by the host.</param>
    /// <param name="device">The host's logical device.</param>
    /// <param name="renderPass">A compatible graphics render pass.</param>
    /// <param name="subpass">Index of the UI subpass.</param>
    /// <param name="samples">Rasterization sample count matching the attachment.</param>
    /// <param name="loadTexture">Optional resolver for image and custom glyph atlas sources.</param>
    public VulkanRenderer(VkInstance instance, VkPhysicalDevice physicalDevice, VkDevice device,
        VkRenderPass renderPass, uint subpass = 0, VkSampleCountFlags samples = VkSampleCountFlags.Count1,
        Func<string, VulkanImageData?>? loadTexture = null)
    {
        if (instance.IsNull || physicalDevice.IsNull || device.IsNull || renderPass.IsNull)
            throw new ArgumentException("Supply valid Vulkan instance, physical device, device and render pass handles.");
        var host = GetApi(instance);
        Api = GetApi(instance, device);
        _loader = loadTexture;
        host.vkGetPhysicalDeviceMemoryProperties(physicalDevice, out _memory);
        var limits = host.vkGetPhysicalDeviceProperties(physicalDevice).limits;
        Alignment = checked((int)Math.Max(16UL, limits.minUniformBufferOffsetAlignment));
        try
        {
            CreateLayouts();
            Solid = CreatePipeline(renderPass, subpass, samples, false);
            Textured = CreatePipeline(renderPass, subpass, samples, true);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures |
        RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform;

    /// <summary>Create one reusable resource set per concurrently submitted frame.</summary>
    public VulkanFrame CreateFrame()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _frames++;
        return new(this);
    }

    internal void Retire() => _frames--;

    /// <inheritdoc />
    public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var frame = Active ?? throw new InvalidOperationException("Draw inside VulkanFrame.Prepare.");
        frame.Capture(vertices, indices, translation, texture, _clip, _transform);
    }

    /// <inheritdoc />
    public RmlTexture LoadTexture(string source)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(source);
        if (_loader is null)
        {
            if (Tga.Load(source) is not { } tga) return default;
            return new(GenerateTexture(tga.Pixels, tga.Width, tga.Height), tga.Width, tga.Height);
        }
        if (_loader(source) is not { } image)
            return default;
        var handle = GenerateTexture(image.Pixels.Span, image.Width, image.Height);
        return new(handle, image.Width, image.Height);
    }

    /// <inheritdoc />
    public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (width <= 0 || height <= 0 || (long)width * height != pixels.Length / 4 || pixels.Length % 4 != 0)
            throw new ArgumentException("Expected one RGBA8 pixel per texel.", nameof(pixels));
        var handle = checked(++_next);
        Images.Add(handle, new(width, height, pixels.ToArray()));
        return handle;
    }

    /// <inheritdoc />
    public void ReleaseTexture(nuint texture) { ObjectDisposedException.ThrowIf(_disposed, this); Images.Remove(texture); }
    /// <inheritdoc />
    public void SetScissor(RmlClip? region) { ObjectDisposedException.ThrowIf(_disposed, this); _clip = region; }
    /// <inheritdoc />
    public void SetTransform(Matrix4x4 transform) { ObjectDisposedException.ThrowIf(_disposed, this); _transform = transform; }

    internal static void Check(VkResult result, [CallerArgumentExpression(nameof(result))] string? operation = null)
    {
        if (result != VkResult.Success)
            throw new RmlException($"Vulkan returned {result} for {operation}.");
    }

    internal VkDeviceMemory Allocate(VkMemoryRequirements requirements, VkMemoryPropertyFlags flags)
    {
        for (int i = 0; i < _memory.memoryTypeCount; i++)
        {
            if ((requirements.memoryTypeBits & (1u << i)) == 0 || (_memory.memoryTypes[i].propertyFlags & flags) != flags)
                continue;
            VkMemoryAllocateInfo info = new() { allocationSize = requirements.size, memoryTypeIndex = (uint)i };
            Check(Api.vkAllocateMemory(&info, out var memory));
            return memory;
        }
        throw new NotSupportedException($"No Vulkan memory type supports {flags}.");
    }

    /// <summary>Destroy owned graphics objects after all frame slots and the UI session have been disposed.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        if (_frames != 0) throw new InvalidOperationException("Dispose all completed Vulkan frames first.");
        _disposed = true;
        Api.vkDestroyPipeline(Textured);
        Api.vkDestroyPipeline(Solid);
        Api.vkDestroyPipelineLayout(Layout);
        Api.vkDestroyDescriptorSetLayout(ImageLayout);
        Api.vkDestroyDescriptorSetLayout(UniformLayout);
        Api.vkDestroySampler(Sampler);
        Images.Clear();
    }
}
