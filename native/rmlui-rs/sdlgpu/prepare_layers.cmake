# Applied to the same hash-checked source as the stencil integration.
function(rmlui_add_sdlgpu_layers header source)
    set(h "${${header}}")
    set(c "${${source}}")
    string(REPLACE "SDL_GPUTextureFormat stencil_format = SDL_GPU_TEXTUREFORMAT_INVALID);"
        "SDL_GPUTextureFormat stencil_format = SDL_GPU_TEXTUREFORMAT_INVALID, bool enable_layers = false);" h "${h}")
    string(REPLACE "\nprivate:" [=[
    Rml::LayerHandle PushLayer() override;
    void CompositeLayers(Rml::LayerHandle source, Rml::LayerHandle destination, Rml::BlendMode blend_mode,
        Rml::Span<const Rml::CompiledFilterHandle> filters) override;
    void PopLayer() override;
    Rml::TextureHandle SaveLayerAsTexture() override;

private:
    struct Layer {
        SDL_GPUTexture* texture = nullptr;
        bool initialized = false;
    };
    const bool layers_enabled;
    const SDL_GPUTextureFormat color_format;
    bool layer_error = false;
    SDL_GPUGraphicsPipeline* replace_texture_pipeline = nullptr;
    SDL_GPUGraphicsPipeline* replace_masked_texture_pipeline = nullptr;
    SDL_GPUTexture* alias_scratch = nullptr;
    Rml::CompiledGeometryHandle layer_quad = 0;
    Layer* playing_layer = nullptr;
    Rml::Vector<Rml::UniquePtr<Layer>> frame_layers;
    Rml::Vector<Layer*> layer_stack;
    SDL_Rect capture_scissor{};

    void CreateLayerPipelines(SDL_GPUGraphicsPipelineCreateInfo info, SDL_GPUColorTargetDescription target, SDL_GPUShader* texture);
    void PrepareLayerFrame();
    void PresentLayers();
    void ReleaseLayerFrame();
    Layer* CreateLayer();
    Layer* FindLayer(Rml::LayerHandle handle) const;
    void SelectLayer(Layer* layer);
    bool EnsureLayerInitialized(Layer* layer);
    void DrawLayerComposite(Layer* source, Layer* destination, Rml::BlendMode mode);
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
        LayerCompositeCommand(Layer* from, Layer* to, Rml::BlendMode mode) : from(from), to(to), mode(mode) {}
        void Update(RenderInterface_SDL_GPU& renderer) override { renderer.DrawLayerComposite(from, to, mode); }
        Layer* from;
        Layer* to;
        Rml::BlendMode mode;
    };
    struct LayerCaptureCommand : Command {
        LayerCaptureCommand(Layer* from, SDL_GPUTexture* to, SDL_Rect region) : from(from), to(to), region(region) {}
        void Update(RenderInterface_SDL_GPU& renderer) override { renderer.CopyLayerTexture(from, to, region); }
        Layer* from;
        SDL_GPUTexture* to;
        SDL_Rect region;
    };

	struct EnableClipMaskCommand : Command]=] h "${h}")

    string(REPLACE "SDL_GPUTextureFormat stencil_format) :\n\tstencil_format(stencil_format), device(device)"
        "SDL_GPUTextureFormat stencil_format, bool enable_layers) :\n\tlayers_enabled(enable_layers), color_format(SDL_GetGPUSwapchainTextureFormat(device, window)), stencil_format(stencil_format), device(device)" c "${c}")
    string(REPLACE "target.format = SDL_GetGPUSwapchainTextureFormat(device, window);" "target.format = color_format;" c "${c}")
    string(REPLACE "\tSDL_ReleaseGPUShader(device, color_shader);"
        "\tif (layers_enabled)\n\t\tCreateLayerPipelines(info, target, texture_shader);\n\tSDL_ReleaseGPUShader(device, color_shader);" c "${c}")
    string(REPLACE "\tCreatePipelines();"
        "\tCreatePipelines();\n\tif (layers_enabled && (!replace_texture_pipeline || (stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID && !replace_masked_texture_pipeline)))\n\t{\n\t\tShutdown();\n\t\tthrow std::runtime_error(\"Failed to create SDL GPU layer pipelines.\");\n\t}" c "${c}")
    string(REPLACE "\tReleaseStencilResources();"
        "\tReleaseStencilResources();\n\tReleaseLayerFrame();\n\tif (replace_texture_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, replace_texture_pipeline);\n\tif (replace_masked_texture_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, replace_masked_texture_pipeline);" c "${c}")
    string(REPLACE "\tSetTransform(nullptr);\n\tEnableScissorRegion(false);"
        "\tPrepareLayerFrame();\n\tSetTransform(nullptr);\n\tEnableScissorRegion(false);" c "${c}")
    string(REPLACE "\tcommands.clear();" "\tcommands.clear();\n\tPresentLayers();" c "${c}")
    string(REPLACE "\t\trender_pass = nullptr;\n\t}\n}\n\nbool RenderInterface_SDL_GPU::BeginCopyPass()"
        "\t\trender_pass = nullptr;\n\t}\n\tReleaseLayerFrame();\n\tif (layer_error) throw std::runtime_error(\"An SDL GPU layer command failed.\");\n}\n\nbool RenderInterface_SDL_GPU::BeginCopyPass()" c "${c}")
    string(REPLACE "\tSDL_GPUColorTargetInfo color_info{};\n\tcolor_info.texture = swapchain_texture;\n\tcolor_info.load_op = SDL_GPU_LOADOP_LOAD;\n\tcolor_info.store_op = SDL_GPU_STOREOP_STORE;"
        "\tauto color_info = ColorTarget();\n\tif (!color_info.texture) return false;" c "${c}")
    string(REPLACE "\t\tfirst_stencil_pass = false;" "\t\tif (playing_layer) playing_layer->initialized = true;\n\t\tfirst_stencil_pass = false;" c "${c}")
    string(REPLACE "\t\tLog::Message(Log::LT_ERROR, \"Failed to begin render pass: %s\", SDL_GetError());"
        "\t\tlayer_error |= layers_enabled;\n\t\tLog::Message(Log::LT_ERROR, \"Failed to begin render pass: %s\", SDL_GetError());" c "${c}")
    string(REPLACE "\t\tif (stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID)\n\t\t{\n\t\t\tShutdown();"
        "\t\tif (layers_enabled || stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID)\n\t\t{\n\t\t\tShutdown();" c "${c}")
    string(REPLACE "\tcommands.push_back(Rml::MakeUnique<EnableScissorRegionCommand>(enable));"
        "\tif (!enable) capture_scissor = {0, 0, static_cast<int>(swapchain_width), static_cast<int>(swapchain_height)};\n\tcommands.push_back(Rml::MakeUnique<EnableScissorRegionCommand>(enable));" c "${c}")
    string(REPLACE "\tcommands.push_back(Rml::MakeUnique<SetScissorRegionCommand>(region));"
        "\tcapture_scissor = {region.Left(), region.Top(), region.Width(), region.Height()};\n\tcommands.push_back(Rml::MakeUnique<SetScissorRegionCommand>(region));" c "${c}")
    set(${header} "${h}" PARENT_SCOPE)
    set(${source} "${c}\n#include \"sdlgpu_layers.hpp\"\n" PARENT_SCOPE)
endfunction()
