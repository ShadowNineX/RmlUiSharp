using Vortice.Vulkan;

namespace RmlUiSharp.Vulkan;

public sealed unsafe partial class VulkanRenderer
{
    private enum StencilPipeline { Disabled, Test, Replace, Increment }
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
        VkDescriptorSetLayout* sets = stackalloc VkDescriptorSetLayout[] { UniformLayout, ImageLayout };
        VkPipelineLayoutCreateInfo info = new() { setLayoutCount = 2, pSetLayouts = sets };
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
        StencilPipeline stencil = StencilPipeline.Disabled)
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
                        compareOp = stencil == StencilPipeline.Test ? VkCompareOp.Equal : VkCompareOp.Always,
                        compareMask = 0xff,
                        writeMask = stencil == StencilPipeline.Test ? 0u : 0xffu
                    };
                    depth.stencilTestEnable = true;
                    depth.front = depth.back = state;
                }
                VkPipelineColorBlendAttachmentState color = new()
                {
                    blendEnable = true,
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
