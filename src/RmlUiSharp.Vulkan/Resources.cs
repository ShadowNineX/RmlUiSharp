using Vortice.Vulkan;
using static RmlUiSharp.Vulkan.VulkanRenderer;

namespace RmlUiSharp.Vulkan;

public sealed unsafe partial class VulkanFrame
{
    private void WriteBuffer()
    {
        var bytes = (ulong)_data.WrittenCount;
        if (_capacity < bytes)
        {
            Api.vkDestroyBuffer(_buffer);
            Api.vkFreeMemory(_memory);
            _buffer = default;
            _memory = default;
            _capacity = 0;
            VkBufferCreateInfo info = new()
            {
                size = Math.Max(65536, bytes + bytes / 2),
                usage = VkBufferUsageFlags.VertexBuffer | VkBufferUsageFlags.IndexBuffer |
                    VkBufferUsageFlags.UniformBuffer | VkBufferUsageFlags.TransferSrc
            };
            Check(Api.vkCreateBuffer(&info, out var buffer));
            _buffer = buffer;
            Api.vkGetBufferMemoryRequirements(_buffer, out var requirements);
            _memory = _owner.Allocate(requirements, VkMemoryPropertyFlags.HostVisible | VkMemoryPropertyFlags.HostCoherent);
            Check(Api.vkBindBufferMemory(_buffer, _memory, 0));
            _capacity = info.size;
        }
        void* data;
        Check(Api.vkMapMemory(_memory, 0, bytes, 0, &data));
        try { _data.WrittenSpan.CopyTo(new Span<byte>(data, _data.WrittenCount)); }
        finally { Api.vkUnmapMemory(_memory); }
    }

    private VkDescriptorSet AllocateSet(VkDescriptorSetLayout layout)
    {
        VkDescriptorSetAllocateInfo alloc = new() { descriptorPool = _pool, descriptorSetCount = 1, pSetLayouts = &layout };
        VkDescriptorSet set;
        Check(Api.vkAllocateDescriptorSets(&alloc, &set));
        return set;
    }

    private void WriteDescriptors()
    {
        VkDescriptorPoolSize* sizes = stackalloc VkDescriptorPoolSize[]
        {
            new(VkDescriptorType.UniformBufferDynamic, 1),
            new(VkDescriptorType.CombinedImageSampler, (uint)_needed.Count)
        };
        VkDescriptorPoolCreateInfo pool = new()
        {
            maxSets = (uint)_needed.Count + 1, poolSizeCount = _needed.Count == 0 ? 1u : 2u, pPoolSizes = sizes
        };
        Check(Api.vkCreateDescriptorPool(&pool, out var descriptors));
        _pool = descriptors;
        _uniform = AllocateSet(_owner.UniformLayout);
        VkDescriptorBufferInfo bufferInfo = new() { buffer = _buffer, range = UniformSize };
        VkWriteDescriptorSet write = new()
        {
            dstSet = _uniform, dstBinding = 1, descriptorType = VkDescriptorType.UniformBufferDynamic,
            descriptorCount = 1, pBufferInfo = &bufferInfo
        };
        Api.vkUpdateDescriptorSets(1, &write, 0, null);
        foreach (var key in _needed.Keys)
        {
            var set = AllocateSet(_owner.ImageLayout);
            VkDescriptorImageInfo imageInfo = new()
            {
                imageView = _images[key].View, imageLayout = VkImageLayout.ShaderReadOnlyOptimal, sampler = _owner.Sampler
            };
            write = new()
            {
                dstSet = set, dstBinding = 2, descriptorType = VkDescriptorType.CombinedImageSampler,
                descriptorCount = 1, pImageInfo = &imageInfo
            };
            Api.vkUpdateDescriptorSets(1, &write, 0, null);
            _descriptors.Add(key, set);
        }
    }

    private sealed class Image : IDisposable
    {
        private readonly VkDeviceApi _api;
        private readonly VkImage _image;
        private readonly VkDeviceMemory _memory;
        private readonly VkExtent3D _extent;
        private static readonly VkImageSubresourceRange Color = new(VkImageAspectFlags.Color, 0, 1, 0, 1);
        internal readonly VkImageView View;

        internal Image(VulkanRenderer owner, int width, int height)
        {
            _api = owner.Api;
            _extent = new(width, height, 1);
            try
            {
                VkImageCreateInfo image = new()
                {
                    imageType = VkImageType.Image2D, format = VkFormat.R8G8B8A8Unorm, extent = _extent,
                    mipLevels = 1, arrayLayers = 1, samples = VkSampleCountFlags.Count1,
                    usage = VkImageUsageFlags.TransferDst | VkImageUsageFlags.Sampled
                };
                Check(_api.vkCreateImage(&image, out _image));
                _api.vkGetImageMemoryRequirements(_image, out var requirements);
                _memory = owner.Allocate(requirements, VkMemoryPropertyFlags.DeviceLocal);
                Check(_api.vkBindImageMemory(_image, _memory, 0));
                VkImageViewCreateInfo view = new()
                {
                    image = _image, viewType = VkImageViewType.Image2D, format = image.format, subresourceRange = Color
                };
                Check(_api.vkCreateImageView(&view, out View));
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void RecordUpload(VkCommandBuffer cmd, VkBuffer buffer, uint offset)
        {
            VkImageMemoryBarrier barrier = new()
            {
                srcQueueFamilyIndex = uint.MaxValue, dstQueueFamilyIndex = uint.MaxValue, image = _image,
                subresourceRange = Color, newLayout = VkImageLayout.TransferDstOptimal, dstAccessMask = VkAccessFlags.TransferWrite
            };
            _api.vkCmdPipelineBarrier(cmd, VkPipelineStageFlags.TopOfPipe, VkPipelineStageFlags.Transfer, 0, 0, null, 0, null, 1, &barrier);
            VkBufferImageCopy copy = new()
            {
                bufferOffset = offset, imageSubresource = new(VkImageAspectFlags.Color, 0, 0, 1), imageExtent = _extent
            };
            _api.vkCmdCopyBufferToImage(cmd, buffer, _image, VkImageLayout.TransferDstOptimal, 1, &copy);
            barrier.oldLayout = barrier.newLayout;
            barrier.newLayout = VkImageLayout.ShaderReadOnlyOptimal;
            barrier.srcAccessMask = VkAccessFlags.TransferWrite;
            barrier.dstAccessMask = VkAccessFlags.ShaderRead;
            _api.vkCmdPipelineBarrier(cmd, VkPipelineStageFlags.Transfer, VkPipelineStageFlags.FragmentShader, 0, 0, null, 0, null, 1, &barrier);
        }

        public void Dispose()
        {
            _api.vkDestroyImageView(View);
            _api.vkDestroyImage(_image);
            _api.vkFreeMemory(_memory);
        }
    }
}
