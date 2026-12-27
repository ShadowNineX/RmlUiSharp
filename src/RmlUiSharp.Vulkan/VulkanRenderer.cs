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
    internal VkPipeline Solid, Textured, Gradient, Creation;
    internal VkPipeline SolidClipped, TexturedClipped, GradientClipped, CreationClipped, MaskReplace, MaskIncrement;
    internal VkSampler Sampler;

    internal readonly Dictionary<nuint, VulkanImageData> Images = [];
    private readonly Func<string, VulkanImageData?>? _loader;
    private nuint _next;
    private nuint _nextShader;
    private readonly Dictionary<nuint, GradientData> _gradients = [];
    private readonly Dictionary<nuint, Vector2> _creations = [];
    private int _frames;
    private bool _disposed;
    private readonly bool _stencilClipMask;
    private bool _clipMaskEnabled;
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
    /// <param name="enableStencilClipMask">Enable clip masks when the host subpass has a writable 8-bit stencil attachment.</param>
    public VulkanRenderer(VkInstance instance, VkPhysicalDevice physicalDevice, VkDevice device,
        VkRenderPass renderPass, uint subpass = 0, VkSampleCountFlags samples = VkSampleCountFlags.Count1,
        Func<string, VulkanImageData?>? loadTexture = null, bool enableStencilClipMask = false)
    {
        if (instance.IsNull || physicalDevice.IsNull || device.IsNull || renderPass.IsNull)
            throw new ArgumentException("Supply valid Vulkan instance, physical device, device and render pass handles.");
        var host = GetApi(instance);
        Api = GetApi(instance, device);
        _loader = loadTexture;
        _stencilClipMask = enableStencilClipMask;
        host.vkGetPhysicalDeviceMemoryProperties(physicalDevice, out _memory);
        var limits = host.vkGetPhysicalDeviceProperties(physicalDevice).limits;
        Alignment = checked((int)Math.Max(16UL, limits.minUniformBufferOffsetAlignment));
        try
        {
            CreateLayouts();
            Solid = CreatePipeline(renderPass, subpass, samples, "shader_frag_color");
            Textured = CreatePipeline(renderPass, subpass, samples, "shader_frag_texture");
            Gradient = CreatePipeline(renderPass, subpass, samples, "shader_frag_gradient");
            Creation = CreatePipeline(renderPass, subpass, samples, "shader_frag_creation");
            if (_stencilClipMask)
            {
                SolidClipped = CreatePipeline(renderPass, subpass, samples, "shader_frag_color", StencilPipeline.Test);
                TexturedClipped = CreatePipeline(renderPass, subpass, samples, "shader_frag_texture", StencilPipeline.Test);
                GradientClipped = CreatePipeline(renderPass, subpass, samples, "shader_frag_gradient", StencilPipeline.Test);
                CreationClipped = CreatePipeline(renderPass, subpass, samples, "shader_frag_creation", StencilPipeline.Test);
                MaskReplace = CreatePipeline(renderPass, subpass, samples, "shader_frag_color", StencilPipeline.Replace);
                MaskIncrement = CreatePipeline(renderPass, subpass, samples, "shader_frag_color", StencilPipeline.Increment);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures |
        RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform | RmlRendererCapabilities.Shaders |
        (_stencilClipMask ? RmlRendererCapabilities.ClipMask : RmlRendererCapabilities.None);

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
        frame.Capture(vertices, indices, translation, texture, _clip, _transform, clipMask: _clipMaskEnabled);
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

    /// <inheritdoc />
    public void EnableClipMask(bool enable)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _clipMaskEnabled = _stencilClipMask && enable;
    }

    /// <inheritdoc />
    public void RenderToClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_stencilClipMask) return;
        if (!_clipMaskEnabled) throw new InvalidOperationException("Enable the clip mask before updating it.");
        var frame = Active ?? throw new InvalidOperationException("Render clip masks inside VulkanFrame.Prepare.");
        frame.CaptureMask(operation, vertices, indices, translation, _clip, _transform);
    }

    internal sealed record GradientData(int Function, Vector2 Point, Vector2 Vector, RmlColorStop[] Stops);

    /// <inheritdoc />
    public nuint CompileShader(string name, RmlShaderParameters parameters)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(name);
        if (name == "shader" && parameters.Value == "creation")
        {
            var size = parameters.Dimensions;
            if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 0 || size.Y <= 0) return 0;
            var creation = checked(++_nextShader);
            _creations.Add(creation, size);
            return creation;
        }
        int function = name switch { "linear-gradient" => 0, "radial-gradient" => 1, "conic-gradient" => 2, _ => -1 };
        if (function < 0 || parameters.ColorStops is not { Count: >= 2 } stops) return 0;
        int count = Math.Min(stops.Count, 16);
        var copy = new RmlColorStop[count];
        for (int i = 0; i < count; i++)
        {
            copy[i] = stops[i];
            if (!float.IsFinite(copy[i].Position) || (i > 0 && copy[i].Position < copy[i - 1].Position)) return 0;
        }
        if (parameters.Repeating && copy[^1].Position <= copy[0].Position) return 0;
        Vector2 point, vector;
        if (function == 0)
        {
            point = parameters.P0;
            vector = parameters.P1 - point;
            if (!float.IsFinite(vector.LengthSquared()) || vector.LengthSquared() <= 0) return 0;
        }
        else if (function == 1)
        {
            point = parameters.Center;
            if (!float.IsFinite(parameters.Radius.X) || !float.IsFinite(parameters.Radius.Y) || parameters.Radius.X <= 0 || parameters.Radius.Y <= 0) return 0;
            vector = Vector2.One / parameters.Radius;
        }
        else
        {
            point = parameters.Center;
            if (!float.IsFinite(parameters.Angle)) return 0;
            vector = new(MathF.Cos(parameters.Angle), MathF.Sin(parameters.Angle));
        }
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(vector.X) || !float.IsFinite(vector.Y)) return 0;
        var handle = checked(++_nextShader);
        _gradients.Add(handle, new(function + (parameters.Repeating ? 3 : 0), point, vector, copy));
        return handle;
    }

    /// <inheritdoc />
    public void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        => RenderShader(shader, vertices, indices, translation, texture, 0);

    /// <summary>Captures a compiled shader draw using the supplied RmlUi elapsed time.</summary>
    /// <param name="shader">Compiled shader handle.</param>
    /// <param name="vertices">Borrowed vertex data.</param>
    /// <param name="indices">Borrowed triangle indices.</param>
    /// <param name="translation">Pixel translation.</param>
    /// <param name="texture">Texture handle, ignored by the supported shaders.</param>
    /// <param name="elapsedTime">Elapsed seconds from the active RmlUi system interface.</param>
    public void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture, double elapsedTime)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var frame = Active ?? throw new InvalidOperationException("Render shaders inside VulkanFrame.Prepare.");
        if (_gradients.TryGetValue(shader, out var gradient))
            frame.Capture(vertices, indices, translation, 0, _clip, _transform, gradient, _clipMaskEnabled);
        else if (_creations.TryGetValue(shader, out var dimensions))
        {
            if (!double.IsFinite(elapsedTime) || !float.IsFinite((float)elapsedTime)) throw new ArgumentOutOfRangeException(nameof(elapsedTime));
            frame.Capture(vertices, indices, translation, 0, _clip, _transform, clipMask: _clipMaskEnabled,
                creation: new Vector3((float)elapsedTime, dimensions.X, dimensions.Y));
        }
        else throw new ArgumentException("Unknown shader handle.", nameof(shader));
    }

    /// <inheritdoc />
    public void ReleaseShader(nuint shader)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _gradients.Remove(shader);
        _creations.Remove(shader);
    }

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
        Api.vkDestroyPipeline(MaskIncrement);
        Api.vkDestroyPipeline(MaskReplace);
        Api.vkDestroyPipeline(CreationClipped);
        Api.vkDestroyPipeline(GradientClipped);
        Api.vkDestroyPipeline(TexturedClipped);
        Api.vkDestroyPipeline(SolidClipped);
        Api.vkDestroyPipeline(Gradient);
        Api.vkDestroyPipeline(Creation);
        Api.vkDestroyPipeline(Textured);
        Api.vkDestroyPipeline(Solid);
        Api.vkDestroyPipelineLayout(Layout);
        Api.vkDestroyDescriptorSetLayout(ImageLayout);
        Api.vkDestroyDescriptorSetLayout(UniformLayout);
        Api.vkDestroySampler(Sampler);
        Images.Clear();
        _gradients.Clear();
        _creations.Clear();
    }
}
