using Vortice.Vulkan;

namespace RmlUiSharp.Vulkan;

public sealed unsafe partial class VulkanRenderer
{
    private enum StencilPipeline { Disabled, Test, Replace, Increment }
    internal sealed class PipelineGroup
    {
        internal VkPipeline Solid, Textured, Gradient, Creation;
        internal VkPipeline SolidClipped, TexturedClipped, GradientClipped, CreationClipped, MaskReplace, MaskIncrement;
        internal VkPipeline Replace, ReplaceClipped, Filter;

        internal void Initialize(VulkanRenderer owner, VkRenderPass pass, uint subpass, VkSampleCountFlags samples, bool layers)
        {
            VkPipeline Build(string name, StencilPipeline stencil = StencilPipeline.Disabled, bool blend = true) =>
                owner.CreatePipeline(pass, subpass, samples, "shader_frag_" + name, stencil, blend);

            Solid = Build("color");
            Textured = Build("texture");
            Gradient = Build("gradient");
            Creation = Build("creation");
            if (layers)
            {
                Replace = Build("texture", blend: false);
                Filter = Build("filter", blend: false);
            }
            if (!owner._stencilClipMask) return;
            SolidClipped = Build("color", StencilPipeline.Test);
            TexturedClipped = Build("texture", StencilPipeline.Test);
            GradientClipped = Build("gradient", StencilPipeline.Test);
            CreationClipped = Build("creation", StencilPipeline.Test);
            MaskReplace = Build("color", StencilPipeline.Replace);
            MaskIncrement = Build("color", StencilPipeline.Increment);
            if (layers) ReplaceClipped = Build("texture", StencilPipeline.Test, false);
        }

        internal void Destroy(VkDeviceApi api)
        {
            api.vkDestroyPipeline(Filter);
            api.vkDestroyPipeline(ReplaceClipped);
            api.vkDestroyPipeline(Replace);
            api.vkDestroyPipeline(MaskIncrement);
            api.vkDestroyPipeline(MaskReplace);
            api.vkDestroyPipeline(CreationClipped);
            api.vkDestroyPipeline(GradientClipped);
            api.vkDestroyPipeline(TexturedClipped);
            api.vkDestroyPipeline(SolidClipped);
            api.vkDestroyPipeline(Gradient);
            api.vkDestroyPipeline(Creation);
            api.vkDestroyPipeline(Textured);
            api.vkDestroyPipeline(Solid);
        }
    }

    // Both passes end with a sampleable image. They differ only in how existing color is loaded.
    private VkRenderPass CreateLayerPass(bool clear)
    {
        VkAttachmentDescription* attachments = stackalloc VkAttachmentDescription[2];
        attachments[0] = new()
        {
            format = VkFormat.R8G8B8A8Unorm, samples = VkSampleCountFlags.Count1,
            loadOp = clear ? VkAttachmentLoadOp.Clear : VkAttachmentLoadOp.Load, storeOp = VkAttachmentStoreOp.Store,
            initialLayout = clear ? VkImageLayout.Undefined : VkImageLayout.ShaderReadOnlyOptimal,
            finalLayout = VkImageLayout.ShaderReadOnlyOptimal
        };
        VkAttachmentReference color = new() { layout = VkImageLayout.ColorAttachmentOptimal };
        VkAttachmentReference depth = new() { attachment = 1, layout = VkImageLayout.DepthStencilAttachmentOptimal };
        VkSubpassDescription subpass = new() { colorAttachmentCount = 1, pColorAttachments = &color };
        if (_stencilClipMask)
        {
            if (LayerStencilFormat == VkFormat.Undefined)
                throw new NotSupportedException("No depth/stencil format is available for Vulkan UI layers.");
            attachments[1] = new()
            {
                format = LayerStencilFormat, samples = VkSampleCountFlags.Count1,
                loadOp = VkAttachmentLoadOp.DontCare, storeOp = VkAttachmentStoreOp.DontCare,
                stencilLoadOp = VkAttachmentLoadOp.Load, stencilStoreOp = VkAttachmentStoreOp.Store,
                initialLayout = depth.layout, finalLayout = depth.layout
            };
            subpass.pDepthStencilAttachment = &depth;
        }

        const VkPipelineStageFlags stages = VkPipelineStageFlags.ColorAttachmentOutput |
            VkPipelineStageFlags.EarlyFragmentTests | VkPipelineStageFlags.LateFragmentTests;
        const VkAccessFlags access = VkAccessFlags.ColorAttachmentRead | VkAccessFlags.ColorAttachmentWrite |
            VkAccessFlags.DepthStencilAttachmentRead | VkAccessFlags.DepthStencilAttachmentWrite;
        // A layer can be written, sampled by another pass, and written again. Include the
        // read-to-write dependency for scratch reuse and preserve the shared stencil.
        VkSubpassDependency* dependencies = stackalloc VkSubpassDependency[2];
        dependencies[0] = new()
        {
            srcSubpass = uint.MaxValue, dstSubpass = 0,
            srcStageMask = stages | VkPipelineStageFlags.FragmentShader, dstStageMask = stages,
            srcAccessMask = access | VkAccessFlags.ShaderRead, dstAccessMask = access
        };
        dependencies[1] = new()
        {
            srcSubpass = 0, dstSubpass = uint.MaxValue,
            srcStageMask = stages, dstStageMask = stages | VkPipelineStageFlags.FragmentShader,
            srcAccessMask = access, dstAccessMask = access | VkAccessFlags.ShaderRead
        };
        VkRenderPassCreateInfo info = new()
        {
            attachmentCount = _stencilClipMask ? 2u : 1u, pAttachments = attachments,
            subpassCount = 1, pSubpasses = &subpass, dependencyCount = 2, pDependencies = dependencies
        };
        Check(Api.vkCreateRenderPass(&info, out var result));
        return result;
    }

    private VkDescriptorSetLayout CreateSet(uint binding, VkDescriptorType type, VkShaderStageFlags stages)
    {
        VkDescriptorSetLayoutBinding entry = new()
        {
            binding = binding, descriptorType = type, descriptorCount = 1, stageFlags = stages
        };
        VkDescriptorSetLayoutCreateInfo info = new() { bindingCount = 1, pBindings = &entry };
        Check(Api.vkCreateDescriptorSetLayout(&info, out var result));
        return result;
    }

    private void CreateLayouts()
    {
        UniformLayout = CreateSet(1, VkDescriptorType.UniformBufferDynamic, VkShaderStageFlags.Vertex | VkShaderStageFlags.Fragment);
        ImageLayout = CreateSet(2, VkDescriptorType.CombinedImageSampler, VkShaderStageFlags.Fragment);
        VkDescriptorSetLayout* sets = stackalloc VkDescriptorSetLayout[] { UniformLayout, ImageLayout, ImageLayout };
        VkPipelineLayoutCreateInfo info = new() { setLayoutCount = 3, pSetLayouts = sets };
        Check(Api.vkCreatePipelineLayout(&info, out Layout));
        VkSamplerCreateInfo sampler = new()
        {
            minFilter = VkFilter.Linear,
            magFilter = VkFilter.Linear,
            addressModeU = VkSamplerAddressMode.ClampToEdge,
            addressModeV = VkSamplerAddressMode.ClampToEdge,
            addressModeW = VkSamplerAddressMode.ClampToEdge
        };
        Check(Api.vkCreateSampler(&sampler, out Sampler));
    }

    private VkShaderModule Shader(string name)
    {
        using var stream = typeof(VulkanRenderer).Assembly.GetManifestResourceStream($"RmlUiSharp.Vulkan.Shaders.{name}.spv")
            ?? throw new InvalidOperationException($"Missing shader {name}.");
        var code = new byte[stream.Length];
        stream.ReadExactly(code);
        fixed (byte* bytes = code)
        {
            VkShaderModuleCreateInfo info = new() { codeSize = (nuint)code.Length, pCode = (uint*)bytes };
            Check(Api.vkCreateShaderModule(&info, out var result));
            return result;
        }
    }

    private VkPipeline CreatePipeline(VkRenderPass pass, uint subpass, VkSampleCountFlags samples, string fragmentName,
        StencilPipeline stencil = StencilPipeline.Disabled, bool blendEnabled = true)
    {
        VkShaderModule vertex = default, fragment = default;
        try
        {
            vertex = Shader("shader_vert");
            fragment = Shader(fragmentName);
            fixed (byte* main = "main"u8)
            {
                VkPipelineShaderStageCreateInfo* shaders = stackalloc VkPipelineShaderStageCreateInfo[]
                {
                    new() { stage = VkShaderStageFlags.Vertex, module = vertex, pName = main },
                    new() { stage = VkShaderStageFlags.Fragment, module = fragment, pName = main }
                };
                VkVertexInputBindingDescription binding = new() { stride = (uint)sizeof(RmlVertex) };
                VkVertexInputAttributeDescription* attributes = stackalloc VkVertexInputAttributeDescription[]
                {
                    new() { location = 0, format = VkFormat.R32G32Sfloat },
                    new() { location = 1, format = VkFormat.R8G8B8A8Unorm, offset = 8 },
                    new() { location = 2, format = VkFormat.R32G32Sfloat, offset = 12 }
                };
                VkPipelineVertexInputStateCreateInfo input = new(1, &binding, 3, attributes);
                VkPipelineInputAssemblyStateCreateInfo assembly = new() { topology = VkPrimitiveTopology.TriangleList };
                VkPipelineRasterizationStateCreateInfo raster = new() { lineWidth = 1, cullMode = VkCullModeFlags.None };
                VkPipelineViewportStateCreateInfo viewport = new() { viewportCount = 1, scissorCount = 1 };
                VkPipelineMultisampleStateCreateInfo multisample = new() { rasterizationSamples = samples };
                VkPipelineDepthStencilStateCreateInfo depth = new() { depthTestEnable = false, depthWriteEnable = false };
                if (stencil != StencilPipeline.Disabled)
                {
                    var state = new VkStencilOpState
                    {
                        failOp = VkStencilOp.Keep,
                        passOp = stencil switch { StencilPipeline.Replace => VkStencilOp.Replace, StencilPipeline.Increment => VkStencilOp.IncrementAndClamp, _ => VkStencilOp.Keep },
                        depthFailOp = VkStencilOp.Keep,
                        compareOp = stencil == StencilPipeline.Replace ? VkCompareOp.Always : VkCompareOp.Equal,
                        compareMask = 0xff,
                        writeMask = stencil == StencilPipeline.Test ? 0u : 0xffu
                    };
                    depth.stencilTestEnable = true;
                    depth.front = depth.back = state;
                }
                VkPipelineColorBlendAttachmentState color = new()
                {
                    blendEnable = blendEnabled,
                    srcColorBlendFactor = VkBlendFactor.One, dstColorBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
                    srcAlphaBlendFactor = VkBlendFactor.One, dstAlphaBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
                    colorWriteMask = stencil is StencilPipeline.Replace or StencilPipeline.Increment ? VkColorComponentFlags.None : VkColorComponentFlags.All
                };
                VkPipelineColorBlendStateCreateInfo blend = new() { attachmentCount = 1, pAttachments = &color };
                VkDynamicState* states = stackalloc VkDynamicState[] { VkDynamicState.Viewport, VkDynamicState.Scissor, VkDynamicState.StencilReference };
                VkPipelineDynamicStateCreateInfo dynamicState = new() { dynamicStateCount = stencil == StencilPipeline.Disabled ? 2u : 3u, pDynamicStates = states };
                VkGraphicsPipelineCreateInfo pipeline = new()
                {
                    stageCount = 2, pStages = shaders, layout = Layout, renderPass = pass, subpass = subpass,
                    pVertexInputState = &input, pInputAssemblyState = &assembly, pViewportState = &viewport,
                    pRasterizationState = &raster, pMultisampleState = &multisample, pDepthStencilState = &depth,
                    pColorBlendState = &blend, pDynamicState = &dynamicState
                };
                Check(Api.vkCreateGraphicsPipeline(pipeline, out var result));
                return result;
            }
        }
        finally
        {
            Api.vkDestroyShaderModule(fragment);
            Api.vkDestroyShaderModule(vertex);
        }
    }
}
