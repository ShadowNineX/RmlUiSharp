using System.Numerics;
using Vortice.Vulkan;
using static Vortice.Vulkan.Vulkan;

namespace RmlUiSharp.Vulkan.Tests;

public sealed class VulkanTests
{
    [Fact]
    public void RejectsNullHostHandles() =>
        Assert.Throws<ArgumentException>(() => new VulkanRenderer(default, default, default, default));

    [Fact]
    public void EnforcesFrameAndRendererLifetime()
    {
        using var host = new OffscreenHost();
        var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        var frame = renderer.CreateFrame();
        Assert.Throws<InvalidOperationException>(renderer.Dispose);
        Assert.Throws<ArgumentException>(() => frame.Prepare(default, 1, 1, () => { }));
        Assert.Throws<ArgumentOutOfRangeException>(() => frame.Prepare(default, 0, 1, () => { }));
        Assert.Throws<ArgumentNullException>(() => frame.Prepare(default, 1, 1, null!));
        frame.Dispose();
        frame.Dispose();
        Assert.Throws<ObjectDisposedException>(() => frame.Prepare(default, 1, 1, () => { }));
        renderer.Dispose();
        renderer.Dispose();
        Assert.Throws<ObjectDisposedException>(renderer.CreateFrame);
        Assert.Throws<ObjectDisposedException>(() => renderer.Draw([], [], default, 0));
        Assert.Throws<ObjectDisposedException>(() => renderer.LoadTexture("missing"));
        Assert.Throws<ObjectDisposedException>(() => renderer.GenerateTexture([0, 0, 0, 0], 1, 1));
        Assert.Throws<ObjectDisposedException>(() => renderer.ReleaseTexture(0));
        Assert.Throws<ObjectDisposedException>(() => renderer.SetScissor(null));
        Assert.Throws<ObjectDisposedException>(() => renderer.SetTransform(Matrix4x4.Identity));
    }

    [Fact]
    public void DefaultTgaLoaderUsesTheFileInterfaceAndPremultipliesPixels()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        byte[] tga = [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 32, 40, 0, 0, 255, 128];
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFileInterface(path =>
            path == "red.tga" ? new MemoryStream(tga) : new MemoryStream(tga[..^1])).Build();
        Assert.Equal(default, renderer.LoadTexture("short.tga"));
        var image = renderer.LoadTexture("red.tga");
        Assert.Equal(1, image.Width);
        Assert.Equal(1, image.Height);
        RmlColor white = new(255, 255, 255);
        RmlVertex[] triangle = [new(new(0, 0), white), new(new(16, 0), white), new(new(0, 16), white)];
        var pixels = host.Submit(frame, () => renderer.Draw(triangle, [0, 1, 2], default, image.Handle));
        Assert.Equal(new byte[] { 128, 0, 0, 128 }, Pixel(pixels, 2, 2));
        renderer.ReleaseTexture(image.Handle);
    }

    [Fact]
    public void RecordsDrawsIntoHostPassAndReadsBackTextureClipAndTransform()
    {
        using var host = new OffscreenHost();
        byte[] sourcePixels = [0, 128, 0, 128];
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass,
            loadTexture: source => source == "atlas" ? new(1, 1, sourcePixels) : null);
        using var frame = renderer.CreateFrame();
        Assert.Throws<InvalidOperationException>(renderer.Dispose);
        Assert.Throws<InvalidOperationException>(frame.RecordDraws);
        Assert.Throws<ArgumentException>(() => renderer.GenerateTexture([1], 1, 1));
        Assert.Throws<InvalidOperationException>(() => renderer.Draw([], [], default, 0));
        Assert.Equal(RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor |
            RmlRendererCapabilities.Transform, renderer.Capabilities);
        Assert.Equal(default, renderer.LoadTexture("missing"));
        var atlas = renderer.LoadTexture("atlas");
        Array.Clear(sourcePixels);
        var white = new RmlColor(255, 255, 255);
        RmlVertex[] triangle = [new(new(0, 0), white), new(new(16, 0), white), new(new(0, 16), white)];
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("gpu", 32, 32);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><div style="display:block;width:8px;height:8px;background-color:#ff0000"/></body></rml>
            """).Show();
        context.Update();

        for (int i = 0; i < 2; i++)
        {
            var pixels = host.Submit(frame, () =>
            {
                context.Render();
                renderer.SetScissor(new(8, 8, 5, 6));
                renderer.SetTransform(Matrix4x4.CreateTranslation(4, 6, 0));
                renderer.Draw(triangle, [0, 1, 2], new(4, 2), atlas.Handle);
                renderer.SetTransform(Matrix4x4.Identity);
                renderer.SetScissor(null);
            });
            Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(pixels, 2, 2));
            Assert.Equal(new byte[] { 0, 128, 0, 128 }, Pixel(pixels, 9, 9));
            Assert.Equal(new byte[4], Pixel(pixels, 14, 9));
            Assert.Equal(new byte[4], Pixel(pixels, 9, 15));
        }
        renderer.ReleaseTexture(atlas.Handle);
        Assert.Throws<ArgumentException>(() => host.Submit(frame, () => renderer.Draw(triangle, [0, 1, 2], default, atlas.Handle)));
        var empty = host.Submit(frame, () => { });
        Assert.All(empty, value => Assert.Equal(0, value));
        frame.Dispose();
        Assert.Throws<ObjectDisposedException>(frame.RecordDraws);
    }

    private static byte[] Pixel(byte[] pixels, int x, int y)
    {
        var offset = (y * 32 + x) * 4;
        return pixels[offset..(offset + 4)];
    }
}

// A tiny external Vulkan host. The renderer does not own any of these objects.
internal sealed unsafe class OffscreenHost : IDisposable
{
    internal readonly VkInstance Instance;
    internal readonly VkPhysicalDevice Physical;
    internal readonly VkDevice Device;
    internal readonly VkRenderPass Pass;
    private readonly VkInstanceApi _instance;
    private readonly VkDeviceApi _api;
    private readonly VkQueue _queue;
    private readonly VkCommandPool _pool;
    private readonly VkCommandBuffer _cmd;
    private readonly VkImage _image;
    private readonly VkDeviceMemory _imageMemory;
    private readonly VkImageView _view;
    private readonly VkFramebuffer _framebuffer;
    private readonly VkBuffer _buffer;
    private readonly VkDeviceMemory _bufferMemory;
    private const int Bytes = 32 * 32 * 4;

    private static void Check(VkResult result) => Assert.Equal(VkResult.Success, result);

    public OffscreenHost()
    {
        try
        {
            if (vkInitialize() != VkResult.Success) Assert.Skip("No Vulkan loader available.");
        }
        catch (DllNotFoundException) { Assert.Skip("No Vulkan loader available."); }
        catch (EntryPointNotFoundException) { Assert.Skip("The Vulkan loader has no required entry point."); }
        VkInstanceCreateInfo instance = new();
        var result = vkCreateInstance(&instance, out Instance);
        if (result == VkResult.ErrorIncompatibleDriver)
        {
            vkShutdown();
            Assert.Skip("No Vulkan driver available.");
        }
        Check(result);
        _instance = GetApi(Instance);
        uint count;
        Check(_instance.vkEnumeratePhysicalDevices(&count, null));
        if (count == 0)
        {
            _instance.vkDestroyInstance();
            vkShutdown();
            Assert.Skip("No Vulkan physical device.");
        }
        var devices = new VkPhysicalDevice[count];
        fixed (VkPhysicalDevice* p = devices)
            Check(_instance.vkEnumeratePhysicalDevices(&count, p));
        Physical = devices[0];
        _instance.vkGetPhysicalDeviceQueueFamilyProperties(Physical, &count, null);
        var queues = new VkQueueFamilyProperties[count];
        fixed (VkQueueFamilyProperties* q = queues)
            _instance.vkGetPhysicalDeviceQueueFamilyProperties(Physical, &count, q);
        uint family = checked((uint)Array.FindIndex(queues, q => q.queueFlags.HasFlag(VkQueueFlags.Graphics)));
        float priority = 1;
        VkDeviceQueueCreateInfo queue = new() { queueCount = 1, queueFamilyIndex = family, pQueuePriorities = &priority };
        VkDeviceCreateInfo device = new() { queueCreateInfoCount = 1, pQueueCreateInfos = &queue };
        Check(_instance.vkCreateDevice(Physical, &device, out Device));
        _api = GetApi(Instance, Device);
        _api.vkGetDeviceQueue(family, 0, out _queue);
        Check(_api.vkCreateCommandPool(family, out _pool));
        VkCommandBufferAllocateInfo alloc = new() { commandBufferCount = 1, commandPool = _pool };
        VkCommandBuffer cmd;
        Check(_api.vkAllocateCommandBuffers(&alloc, &cmd));
        _cmd = cmd;

        VkImageCreateInfo image = new()
        {
            imageType = VkImageType.Image2D, extent = new(32, 32, 1), format = VkFormat.R8G8B8A8Unorm,
            mipLevels = 1, arrayLayers = 1, samples = VkSampleCountFlags.Count1,
            usage = VkImageUsageFlags.ColorAttachment | VkImageUsageFlags.TransferSrc
        };
        Check(_api.vkCreateImage(&image, out _image));
        _api.vkGetImageMemoryRequirements(_image, out var requirement);
        _imageMemory = Allocate(requirement, VkMemoryPropertyFlags.DeviceLocal);
        Check(_api.vkBindImageMemory(_image, _imageMemory, 0));
        VkImageViewCreateInfo view = new()
        {
            image = _image, viewType = VkImageViewType.Image2D, format = image.format,
            subresourceRange = new(VkImageAspectFlags.Color, 0, 1, 0, 1)
        };
        Check(_api.vkCreateImageView(&view, out _view));
        VkAttachmentDescription color = new()
        {
            format = image.format, samples = image.samples, loadOp = VkAttachmentLoadOp.Clear, storeOp = VkAttachmentStoreOp.Store,
            finalLayout = VkImageLayout.TransferSrcOptimal
        };
        VkAttachmentReference attachment = new() { layout = VkImageLayout.ColorAttachmentOptimal };
        VkSubpassDescription subpass = new() { colorAttachmentCount = 1, pColorAttachments = &attachment };
        VkRenderPassCreateInfo pass = new()
        {
            attachmentCount = 1, pAttachments = &color, subpassCount = 1, pSubpasses = &subpass
        };
        Check(_api.vkCreateRenderPass(&pass, out Pass));
        var target = _view;
        VkFramebufferCreateInfo framebuffer = new()
        {
            renderPass = Pass, attachmentCount = 1, pAttachments = &target, width = 32, height = 32, layers = 1
        };
        Check(_api.vkCreateFramebuffer(&framebuffer, out _framebuffer));
        VkBufferCreateInfo buffer = new() { size = Bytes, usage = VkBufferUsageFlags.TransferDst };
        Check(_api.vkCreateBuffer(&buffer, out _buffer));
        _api.vkGetBufferMemoryRequirements(_buffer, out requirement);
        _bufferMemory = Allocate(requirement, VkMemoryPropertyFlags.HostVisible | VkMemoryPropertyFlags.HostCoherent);
        Check(_api.vkBindBufferMemory(_buffer, _bufferMemory, 0));
    }

    private VkDeviceMemory Allocate(VkMemoryRequirements requirements, VkMemoryPropertyFlags flags)
    {
        _instance.vkGetPhysicalDeviceMemoryProperties(Physical, out var memory);
        for (int i = 0; i < memory.memoryTypeCount; i++)
        {
            if ((requirements.memoryTypeBits & (1u << i)) == 0 || !memory.memoryTypes[i].propertyFlags.HasFlag(flags))
                continue;
            VkMemoryAllocateInfo info = new() { allocationSize = requirements.size, memoryTypeIndex = (uint)i };
            Check(_api.vkAllocateMemory(&info, out var result));
            return result;
        }
        throw new NotSupportedException($"No matching memory type for {flags}.");
    }

    internal byte[] Submit(VulkanFrame frame, Action render)
    {
        Check(_api.vkResetCommandPool(_pool, 0));
        VkCommandBufferBeginInfo begin = new();
        Check(_api.vkBeginCommandBuffer(_cmd, &begin));
        frame.Prepare(_cmd, 32, 32, render);
        VkClearValue clear = new(0, 0, 0, 0);
        VkRenderPassBeginInfo pass = new()
        {
            renderPass = Pass, framebuffer = _framebuffer, renderArea = new(0, 0, 32, 32),
            clearValueCount = 1, pClearValues = &clear
        };
        _api.vkCmdBeginRenderPass(_cmd, &pass, VkSubpassContents.Inline);
        frame.RecordDraws();
        _api.vkCmdEndRenderPass(_cmd);
        VkMemoryBarrier barrier = new() { srcAccessMask = VkAccessFlags.ColorAttachmentWrite, dstAccessMask = VkAccessFlags.TransferRead };
        _api.vkCmdPipelineBarrier(_cmd, VkPipelineStageFlags.ColorAttachmentOutput, VkPipelineStageFlags.Transfer, 0, 1, &barrier, 0, null, 0, null);
        VkBufferImageCopy copy = new() { imageSubresource = new(VkImageAspectFlags.Color, 0, 0, 1), imageExtent = new(32, 32, 1) };
        _api.vkCmdCopyImageToBuffer(_cmd, _image, VkImageLayout.TransferSrcOptimal, _buffer, 1, &copy);
        barrier.srcAccessMask = VkAccessFlags.TransferWrite;
        barrier.dstAccessMask = VkAccessFlags.HostRead;
        _api.vkCmdPipelineBarrier(_cmd, VkPipelineStageFlags.Transfer, VkPipelineStageFlags.Host, 0, 1, &barrier, 0, null, 0, null);
        Check(_api.vkEndCommandBuffer(_cmd));
        var cmd = _cmd;
        VkSubmitInfo submit = new() { commandBufferCount = 1, pCommandBuffers = &cmd };
        Check(_api.vkQueueSubmit(_queue, 1, &submit, default));
        Check(_api.vkDeviceWaitIdle());
        void* data;
        Check(_api.vkMapMemory(_bufferMemory, 0, Bytes, 0, &data));
        try { return new ReadOnlySpan<byte>(data, Bytes).ToArray(); }
        finally { _api.vkUnmapMemory(_bufferMemory); }
    }

    public void Dispose()
    {
        _api.vkDestroyBuffer(_buffer);
        _api.vkFreeMemory(_bufferMemory);
        _api.vkDestroyFramebuffer(_framebuffer);
        _api.vkDestroyRenderPass(Pass);
        _api.vkDestroyImageView(_view);
        _api.vkDestroyImage(_image);
        _api.vkFreeMemory(_imageMemory);
        _api.vkDestroyCommandPool(_pool);
        _api.vkDestroyDevice();
        _instance.vkDestroyInstance();
        vkShutdown();
    }
}
