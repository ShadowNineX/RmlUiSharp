#pragma once

void RenderInterface_SDL_GPU::CreateLayerPipelines(SDL_GPUGraphicsPipelineCreateInfo info, SDL_GPUColorTargetDescription target,
    SDL_GPUShader* texture) {
    target.blend_state.enable_blend = false;
    info.target_info.color_target_descriptions = &target;
    info.fragment_shader = texture;
    replace_texture_pipeline = SDL_CreateGPUGraphicsPipeline(device, &info);
    if (stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID) {
        auto& stencil = info.depth_stencil_state;
        stencil.enable_stencil_test = true;
        stencil.compare_mask = 0xff;
        stencil.front_stencil_state = {SDL_GPU_STENCILOP_KEEP, SDL_GPU_STENCILOP_KEEP, SDL_GPU_STENCILOP_KEEP, SDL_GPU_COMPAREOP_EQUAL};
        stencil.back_stencil_state = stencil.front_stencil_state;
        replace_masked_texture_pipeline = SDL_CreateGPUGraphicsPipeline(device, &info);
    }
}

SDL_GPUTexture* RenderInterface_SDL_GPU::CreateLayerTexture(uint32_t width, uint32_t height) {
    SDL_GPUTextureCreateInfo desc{};
    desc.type = SDL_GPU_TEXTURETYPE_2D;
    desc.format = color_format;
    desc.usage = SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER;
    desc.width = width;
    desc.height = height;
    desc.layer_count_or_depth = 1;
    desc.num_levels = 1;
    desc.sample_count = SDL_GPU_SAMPLECOUNT_1;
    return SDL_CreateGPUTexture(device, &desc);
}

RenderInterface_SDL_GPU::Layer* RenderInterface_SDL_GPU::CreateLayer() {
    auto layer = Rml::MakeUnique<Layer>();
    auto* entry = layer.get();
    frame_layers.push_back(std::move(layer));
    entry->texture = CreateLayerTexture(swapchain_width, swapchain_height);
    layer_error |= entry->texture == nullptr;
    return entry;
}

void RenderInterface_SDL_GPU::PrepareLayerFrame() {
    if (!layers_enabled) return;
    layer_error = false;
    try {
        auto* base = CreateLayer();
        if (!base->texture) throw std::runtime_error("Failed to create the SDL GPU base layer.");
        layer_stack.push_back(base);
        playing_layer = base;
        const float width = static_cast<float>(swapchain_width);
        const float height = static_cast<float>(swapchain_height);
        const ColourbPremultiplied white(255, 255, 255, 255);
        const Vertex quad[] = {{{0, 0}, white, {0, 0}}, {{width, 0}, white, {1, 0}},
            {{width, height}, white, {1, 1}}, {{0, height}, white, {0, 1}}};
        const int indices[] = {0, 1, 2, 0, 2, 3};
        layer_quad = CompileGeometry({quad, 4}, {indices, 6});
        if (!layer_quad) throw std::runtime_error("Failed to create the SDL GPU layer quad.");
    } catch (...) {
        if (copy_pass) {
            SDL_EndGPUCopyPass(copy_pass);
            copy_pass = nullptr;
        }
        ReleaseLayerFrame();
        throw;
    }
}

void RenderInterface_SDL_GPU::PresentLayers() {
    if (!layers_enabled || layer_stack.empty()) return;
    layer_error |= layer_stack.size() != 1;
    auto* base = layer_stack.front();
    if (!layer_error && base->initialized) {
        SelectLayer(nullptr);
        clip_enabled = false;
        transform = proj;
        scissor = {0, 0, static_cast<int>(swapchain_width), static_cast<int>(swapchain_height)};
        DrawGeometry(layer_quad, {}, reinterpret_cast<TextureHandle>(base->texture), texture_pipeline, 0);
    }
}

void RenderInterface_SDL_GPU::ReleaseLayerFrame() {
    if (layer_quad) {
        ReleaseGeometryCommand(layer_quad).Update(*this);
        layer_quad = 0;
    }
    // SDL releases the resources after the recorded GPU commands finish using them.
    for (const auto& layer : frame_layers)
        if (layer->texture) SDL_ReleaseGPUTexture(device, layer->texture);
    if (alias_scratch) SDL_ReleaseGPUTexture(device, alias_scratch);
    alias_scratch = nullptr;
    playing_layer = nullptr;
    frame_layers.clear();
    layer_stack.clear();
}

SDL_GPUColorTargetInfo RenderInterface_SDL_GPU::ColorTarget() const {
    SDL_GPUColorTargetInfo result{};
    result.texture = playing_layer ? playing_layer->texture : swapchain_texture;
    result.load_op = playing_layer && !playing_layer->initialized ? SDL_GPU_LOADOP_CLEAR : SDL_GPU_LOADOP_LOAD;
    result.store_op = SDL_GPU_STOREOP_STORE;
    return result;
}

void RenderInterface_SDL_GPU::SelectLayer(Layer* layer) {
    if (playing_layer == layer) return;
    if (render_pass) {
        SDL_EndGPURenderPass(render_pass);
        render_pass = nullptr;
    }
    playing_layer = layer;
}

bool RenderInterface_SDL_GPU::EnsureLayerInitialized(Layer* layer) {
    if (!layer->texture) return false;
    if (layer->initialized) return true;
    SelectLayer(layer);
    return BeginRenderPass();
}

RenderInterface_SDL_GPU::Layer* RenderInterface_SDL_GPU::FindLayer(LayerHandle handle) const {
    if (handle == 0) return layer_stack.front();
    auto* layer = reinterpret_cast<Layer*>(handle);
    return std::find(layer_stack.begin(), layer_stack.end(), layer) == layer_stack.end() ? nullptr : layer;
}

LayerHandle RenderInterface_SDL_GPU::PushLayer() {
    if (layer_stack.empty()) return 0;
    auto* layer = CreateLayer();
    layer_stack.push_back(layer);
    commands.push_back(Rml::MakeUnique<LayerTargetCommand>(layer));
    return reinterpret_cast<LayerHandle>(layer);
}

void RenderInterface_SDL_GPU::PopLayer() {
    if (layer_stack.size() <= 1) return;
    layer_stack.pop_back();
    commands.push_back(Rml::MakeUnique<LayerTargetCommand>(layer_stack.back()));
}

void RenderInterface_SDL_GPU::CompositeLayers(LayerHandle source, LayerHandle destination, BlendMode mode,
    Span<const CompiledFilterHandle> filters) {
    if (layer_stack.empty()) return;
    auto* from = FindLayer(source);
    auto* to = FindLayer(destination);
    if (!from || !to || !filters.empty()) {
        layer_error = true;
        return;
    }
    commands.push_back(Rml::MakeUnique<LayerCompositeCommand>(from, to, mode));
}

void RenderInterface_SDL_GPU::DrawLayerComposite(Layer* from, Layer* to, BlendMode mode) {
    if (layer_error || (clip_enabled && (clip_reference == 0 || clip_reference > 255))) return;
    auto* previous = playing_layer;
    if (!EnsureLayerInitialized(from) || !to->texture) {
        layer_error = true;
        SelectLayer(previous);
        return;
    }
    auto* input = from->texture;
    if (from == to) {
        // The destination cannot also be bound as a sampler during the composite pass.
        if (!alias_scratch) alias_scratch = CreateLayerTexture(swapchain_width, swapchain_height);
        if (alias_scratch)
            CopyLayerTexture(from, alias_scratch, {0, 0, static_cast<int>(swapchain_width), static_cast<int>(swapchain_height)});
        else
            layer_error = true;
        input = alias_scratch;
    }
    if (!layer_error) {
        SelectLayer(to);
        const auto matrix = transform;
        transform = proj;
        const auto pipeline = mode == BlendMode::Replace ?
            (clip_enabled ? replace_masked_texture_pipeline : replace_texture_pipeline) :
            (clip_enabled ? masked_texture_pipeline : texture_pipeline);
        DrawGeometry(layer_quad, {}, reinterpret_cast<TextureHandle>(input), pipeline, static_cast<uint8_t>(clip_reference));
        transform = matrix;
    }
    SelectLayer(previous);
}

void RenderInterface_SDL_GPU::CopyLayerTexture(Layer* from, SDL_GPUTexture* to, SDL_Rect region) {
    auto* previous = playing_layer;
    if (EnsureLayerInitialized(from) && BeginCopyPass()) {
        const SDL_GPUTextureLocation source{from->texture, 0, 0, static_cast<uint32_t>(region.x), static_cast<uint32_t>(region.y), 0};
        const SDL_GPUTextureLocation destination{to, 0, 0, 0, 0, 0};
        SDL_CopyGPUTextureToTexture(copy_pass, &source, &destination, region.w, region.h, 1, false);
    }
    else {
        layer_error = true;
    }
    SelectLayer(previous);
}

TextureHandle RenderInterface_SDL_GPU::SaveLayerAsTexture() {
    if (layer_stack.empty() || layer_error) return 0;
    const auto region = capture_scissor;
    if (region.x < 0 || region.y < 0 || region.w <= 0 || region.h <= 0 ||
        int64_t(region.x) + region.w > swapchain_width || int64_t(region.y) + region.h > swapchain_height) return 0;
    auto* texture = CreateLayerTexture(region.w, region.h);
    if (!texture) return 0;
    try { commands.push_back(Rml::MakeUnique<LayerCaptureCommand>(layer_stack.back(), texture, region)); }
    catch (...) { SDL_ReleaseGPUTexture(device, texture); throw; }
    return reinterpret_cast<TextureHandle>(texture);
}
