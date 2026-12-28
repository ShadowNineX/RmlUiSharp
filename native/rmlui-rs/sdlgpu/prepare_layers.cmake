# Applied to the same hash-checked source as the stencil integration.
function(rmlui_add_sdlgpu_layers header source)
    set(h "${${header}}")
    set(c "${${source}}")
    string(REPLACE "#include <stdexcept>" "#include <stdexcept>\n#include \"shaders/color_transform_compiled.hpp\"\n#include \"shaders/spatial_filter_compiled.hpp\"" c "${c}")
    string(REPLACE "\tShaderTypeVert,\n\tShaderTypeCount,"
        "\tShaderTypeVert,\n\tShaderTypeColorTransform,\n\tShaderTypeSpatialFilter,\n\tShaderTypeCount," c "${c}")
    string(REPLACE "0, SDL_GPU_SHADERSTAGE_VERTEX}};"
        "0, SDL_GPU_SHADERSTAGE_VERTEX},\n\t{{X(sdl_color_transform_spirv), X(sdl_color_transform_msl), X(sdl_color_transform_dxil)}, 1, 1, SDL_GPU_SHADERSTAGE_FRAGMENT},\n\t{{X(sdl_spatial_filter_spirv), X(sdl_spatial_filter_msl), X(sdl_spatial_filter_dxil)}, 1, 1, SDL_GPU_SHADERSTAGE_FRAGMENT}};" c "${c}")
    string(REPLACE "#pragma once" "#pragma once\n#include \"sdlgpu_color_transform.hpp\"\n#include \"sdlgpu_spatial.hpp\"" h "${h}")
    string(REPLACE "SDL_GPUTextureFormat stencil_format = SDL_GPU_TEXTUREFORMAT_INVALID);"
        "SDL_GPUTextureFormat stencil_format = SDL_GPU_TEXTUREFORMAT_INVALID, bool enable_layers = false);" h "${h}")
    string(REPLACE "\nprivate:" [=[
    Rml::LayerHandle PushLayer() override;
    void CompositeLayers(Rml::LayerHandle source, Rml::LayerHandle destination, Rml::BlendMode blend_mode,
        Rml::Span<const Rml::CompiledFilterHandle> filters) override;
    void PopLayer() override;
    Rml::TextureHandle SaveLayerAsTexture() override;
    Rml::CompiledFilterHandle SaveLayerAsMaskImage() override;
    Rml::CompiledFilterHandle CompileFilter(const Rml::String& name, const Rml::Dictionary& parameters) override;
    void ReleaseFilter(Rml::CompiledFilterHandle handle) override;

private:
    friend struct SdlGpuRendererTestAccess;
    struct Layer {
        SDL_GPUTexture* texture = nullptr;
        bool initialized = false;
    };
    struct MaskSurface {
        ~MaskSurface() { if (texture) SDL_ReleaseGPUTexture(device, texture); }
        SDL_GPUDevice* device = nullptr;
        SDL_GPUTexture* texture = nullptr;
        uint32_t width = 0;
        uint32_t height = 0;
        bool available = false;
        bool usable = true;
    };
    struct LayerFilter {
        Rml::SharedPtr<MaskSurface> mask;
        float opacity = 1.f;
        std::optional<SdlGpuColorTransform> color_transform;
        std::optional<SdlGpuSpatialFilter> spatial;
    };
    using FilterList = Rml::Vector<Rml::SharedPtr<LayerFilter>>;
    Rml::UnorderedMap<Rml::CompiledFilterHandle, Rml::SharedPtr<LayerFilter>> layer_filters;
    const bool layers_enabled;
    const SDL_GPUTextureFormat color_format;
    bool layer_error = false;
    bool captured_layer_texture = false;
    SDL_GPUGraphicsPipeline* replace_texture_pipeline = nullptr;
    SDL_GPUGraphicsPipeline* replace_masked_texture_pipeline = nullptr;
    Layer alias_scratch;
    Layer color_scratch;
    Layer shadow_scratch;
    SDL_GPUGraphicsPipeline* spatial_filter_pipeline = nullptr;
    SDL_GPUGraphicsPipeline* color_transform_pipeline = nullptr;
    SDL_GPUGraphicsPipeline* opacity_filter_pipeline = nullptr;
    SDL_GPUGraphicsPipeline* mask_filter_pipeline = nullptr;
    Rml::CompiledGeometryHandle layer_quad = 0;
    Layer* playing_layer = nullptr;
    Rml::Vector<Rml::UniquePtr<Layer>> frame_layers;
    Rml::Vector<SDL_GPUTexture*> layer_surfaces;
    Rml::Vector<Rml::SharedPtr<MaskSurface>> mask_surfaces;
    Rml::Vector<Layer*> layer_stack;
    SDL_Rect capture_scissor{};

    void CreateLayerPipelines(SDL_GPUGraphicsPipelineCreateInfo info, SDL_GPUColorTargetDescription target, SDL_GPUShader* color, SDL_GPUShader* texture, SDL_GPUShader* color_transform, SDL_GPUShader* spatial);
    void PrepareLayerFrame();
    void PresentLayers();
    void ReleaseLayerFrame();
    void ReleaseFailedFrameResources();
    Layer* CreateLayer();
    Layer* FindLayer(Rml::LayerHandle handle) const;
    void SelectLayer(Layer* layer);
    bool EnsureLayerInitialized(Layer* layer);
    void DrawLayerComposite(Layer* source, Layer* destination, Rml::BlendMode mode, const FilterList& filters);
    void ApplyLayerFilters(const FilterList& filters, SDL_GPUTexture*& input);
    bool DrawSpatialPass(Layer& source, Layer& destination, SDL_Rect output, const SdlGpuSpatialUniform& uniform);
    Layer* ApplySpatialFilter(Layer& source, Layer& temp, SDL_Rect bounds, const SdlGpuSpatialFilter& filter);
    Layer* BlurLayer(Layer& source, Layer& temp, SDL_Rect bounds, float sigma);
    Rml::CompiledFilterHandle RegisterFilter(Rml::SharedPtr<LayerFilter> filter);
    Rml::SharedPtr<MaskSurface> AcquireMaskSurface();
    void CopyLayerTexture(Layer* source, SDL_GPUTexture* destination, SDL_Rect region);
    SDL_GPUTexture* CreateLayerTexture(uint32_t width, uint32_t height);
    SDL_GPUColorTargetInfo ColorTarget() const;
]=] h "${h}")
    string(REPLACE "\n\tstruct EnableClipMaskCommand : Command" [=[
    struct LayerTargetCommand : Command {
        explicit LayerTargetCommand(Layer* layer) : layer(layer) {}
        void Update(RenderInterface_SDL_GPU& renderer) override { renderer.SelectLayer(layer); }
        Layer* layer;
    };
    struct LayerCompositeCommand : Command {
        LayerCompositeCommand(Layer* from, Layer* to, Rml::BlendMode mode, FilterList filters)
            : from(from), to(to), mode(mode), filters(std::move(filters)) {}
        void Update(RenderInterface_SDL_GPU& renderer) override { renderer.DrawLayerComposite(from, to, mode, filters); }
        Layer* from;
        Layer* to;
        Rml::BlendMode mode;
        FilterList filters;
    };
    struct LayerCaptureCommand : Command {
        LayerCaptureCommand(Layer* from, SDL_GPUTexture* to, SDL_Rect region) : from(from), to(to), region(region) {}
        void Update(RenderInterface_SDL_GPU& renderer) override { renderer.CopyLayerTexture(from, to, region); }
        Layer* from;
        SDL_GPUTexture* to;
        SDL_Rect region;
    };

    struct LayerMaskCaptureCommand : Command {
        LayerMaskCaptureCommand(Layer* from, Rml::SharedPtr<LayerFilter> filter) : from(from), filter(std::move(filter)) {}
        void Update(RenderInterface_SDL_GPU& renderer) override {
            const auto& mask = *filter->mask;
            renderer.CopyLayerTexture(from, mask.texture, {0, 0, static_cast<int>(mask.width), static_cast<int>(mask.height)});
        }
        Layer* from;
        Rml::SharedPtr<LayerFilter> filter;
    };

	struct EnableClipMaskCommand : Command]=] h "${h}")

    string(REPLACE "SDL_GPUTextureFormat stencil_format) :\n\tstencil_format(stencil_format), device(device)"
        "SDL_GPUTextureFormat stencil_format, bool enable_layers) :\n\tlayers_enabled(enable_layers), color_format(SDL_GetGPUSwapchainTextureFormat(device, window)), stencil_format(stencil_format), device(device)" c "${c}")
    string(REPLACE "target.format = SDL_GetGPUSwapchainTextureFormat(device, window);" "target.format = color_format;" c "${c}")
    string(REPLACE "\tSDL_ReleaseGPUShader(device, color_shader);"
        "\tif (layers_enabled)\n\t{\n\t\tSDL_GPUShader* filter_shader = CreateShaderFromMemory(device, ShaderTypeColorTransform);\n\t\tSDL_GPUShader* spatial_shader = CreateShaderFromMemory(device, ShaderTypeSpatialFilter);\n\t\tif (filter_shader && spatial_shader)\n\t\t\tCreateLayerPipelines(info, target, color_shader, texture_shader, filter_shader, spatial_shader);\n\t\tif (filter_shader) SDL_ReleaseGPUShader(device, filter_shader);\n\t\tif (spatial_shader) SDL_ReleaseGPUShader(device, spatial_shader);\n\t}\n\tSDL_ReleaseGPUShader(device, color_shader);" c "${c}")
    string(REPLACE "\tCreatePipelines();"
        "\tCreatePipelines();\n\tif (layers_enabled && (!replace_texture_pipeline || !color_transform_pipeline || !spatial_filter_pipeline || !opacity_filter_pipeline || !mask_filter_pipeline || (stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID && !replace_masked_texture_pipeline)))\n\t{\n\t\tShutdown();\n\t\tthrow std::runtime_error(\"Failed to create SDL GPU layer pipelines.\");\n\t}" c "${c}")
    string(REPLACE "\tReleaseStencilResources();"
        "\tReleaseStencilResources();\n\tReleaseLayerFrame();\n\tif (spatial_filter_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, spatial_filter_pipeline);\n\tif (color_transform_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, color_transform_pipeline);\n\tif (opacity_filter_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, opacity_filter_pipeline);\n\tif (mask_filter_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, mask_filter_pipeline);\n\tif (replace_texture_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, replace_texture_pipeline);\n\tif (replace_masked_texture_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, replace_masked_texture_pipeline);" c "${c}")
    string(REPLACE "\tSetTransform(nullptr);\n\tEnableScissorRegion(false);"
        "\tPrepareLayerFrame();\n\tSetTransform(nullptr);\n\tEnableScissorRegion(false);" c "${c}")
    string(REPLACE "\tcommands.clear();" "\tcommands.clear();\n\tPresentLayers();" c "${c}")
    string(REPLACE "\t\trender_pass = nullptr;\n\t}\n}\n\nbool RenderInterface_SDL_GPU::BeginCopyPass()"
        "\t\trender_pass = nullptr;\n\t}\n\tReleaseLayerFrame();\n\tif (layer_error || stencil_pass_error || geometry_upload_error) ReleaseFailedFrameResources();\n\tif (geometry_upload_error) throw std::runtime_error(\"An SDL GPU geometry upload failed.\");\n\tif (stencil_pass_error) throw std::runtime_error(\"An SDL GPU clip mask command failed.\");\n\tif (layer_error) throw std::runtime_error(\"An SDL GPU layer command failed.\");\n}\n\nbool RenderInterface_SDL_GPU::BeginCopyPass()" c "${c}")
    string(REPLACE "\tSDL_GPUColorTargetInfo color_info{};\n\tcolor_info.texture = swapchain_texture;\n\tcolor_info.load_op = SDL_GPU_LOADOP_LOAD;\n\tcolor_info.store_op = SDL_GPU_STOREOP_STORE;"
        "\tauto color_info = ColorTarget();\n\tif (!color_info.texture) return false;" c "${c}")
    string(REPLACE "\t\tfirst_stencil_pass = false;" "\t\tif (playing_layer) playing_layer->initialized = true;\n\t\tfirst_stencil_pass = false;" c "${c}")
    string(REPLACE "\t\tLog::Message(Log::LT_ERROR, \"Failed to begin render pass: %s\", SDL_GetError());"
        "\t\tlayer_error |= layers_enabled;\n\t\tLog::Message(Log::LT_ERROR, \"Failed to begin render pass: %s\", SDL_GetError());" c "${c}")
    string(REPLACE "\tcommands.push_back(Rml::MakeUnique<EnableScissorRegionCommand>(enable));"
        "\tif (!enable) capture_scissor = {0, 0, static_cast<int>(swapchain_width), static_cast<int>(swapchain_height)};\n\tcommands.push_back(Rml::MakeUnique<EnableScissorRegionCommand>(enable));" c "${c}")
    string(REPLACE "\tcommands.push_back(Rml::MakeUnique<SetScissorRegionCommand>(region));"
        "\tcapture_scissor = {region.Left(), region.Top(), region.Width(), region.Height()};\n\tcommands.push_back(Rml::MakeUnique<SetScissorRegionCommand>(region));" c "${c}")
    set(${header} "${h}" PARENT_SCOPE)
    set(${source} "${c}\n#include \"sdlgpu_layers.hpp\"\n" PARENT_SCOPE)
endfunction()
