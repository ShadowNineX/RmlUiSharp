#pragma once
#include <RmlUi/Core/Dictionary.h>
#include <algorithm>
#include <cmath>
#include <memory>

#include "sdlgpu_spatial_filters.hpp"

void RenderInterface_SDL_GPU::CreateLayerPipelines(SDL_GPUGraphicsPipelineCreateInfo info, SDL_GPUColorTargetDescription target,
    SDL_GPUShader* color, SDL_GPUShader* texture, SDL_GPUShader* color_transform, SDL_GPUShader* spatial) {
    target.blend_state.enable_blend = false;
    info.target_info.color_target_descriptions = &target;
    info.fragment_shader = texture;
    replace_texture_pipeline = SDL_CreateGPUGraphicsPipeline(device, &info);
    info.fragment_shader = color_transform;
    color_transform_pipeline = SDL_CreateGPUGraphicsPipeline(device, &info);
    info.fragment_shader = spatial;
    spatial_filter_pipeline = SDL_CreateGPUGraphicsPipeline(device, &info);
    info.fragment_shader = texture;
    // Filter the scratch target in place through fixed-function blending.
    // The pinned texture shader supplies mask alpha while the destination provides the premultiplied content.
    target.blend_state.src_color_blendfactor = SDL_GPU_BLENDFACTOR_ZERO;
    target.blend_state.src_alpha_blendfactor = SDL_GPU_BLENDFACTOR_ZERO;
    target.blend_state.dst_color_blendfactor = SDL_GPU_BLENDFACTOR_SRC_ALPHA;
    target.blend_state.dst_alpha_blendfactor = SDL_GPU_BLENDFACTOR_SRC_ALPHA;
    target.blend_state.enable_blend = true;
    mask_filter_pipeline = SDL_CreateGPUGraphicsPipeline(device, &info);
    target.blend_state.dst_color_blendfactor = SDL_GPU_BLENDFACTOR_CONSTANT_COLOR;
    target.blend_state.dst_alpha_blendfactor = SDL_GPU_BLENDFACTOR_CONSTANT_COLOR;
    info.fragment_shader = color;
    opacity_filter_pipeline = SDL_CreateGPUGraphicsPipeline(device, &info);

    info.fragment_shader = texture;
    target.blend_state.enable_blend = false;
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
    const auto depth = layer_stack.size();
    if (depth == layer_surfaces.size()) {
        // Queued commands play in stack order, so sibling layers can share the same GPU target.
        layer_surfaces.push_back(nullptr);
        layer_surfaces.back() = CreateLayerTexture(swapchain_width, swapchain_height);
    }
    auto layer = Rml::MakeUnique<Layer>();
    auto* entry = layer.get();
    // Distinct logical layers retain distinct initialization state until their commands play.
    entry->texture = layer_surfaces[depth];
    frame_layers.push_back(std::move(layer));
    layer_error |= entry->texture == nullptr;
    return entry;
}

void RenderInterface_SDL_GPU::PrepareLayerFrame() {
    if (!layers_enabled) return;
    layer_error = false;
    captured_layer_texture = false;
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
    if (!layer_error && !stencil_pass_error && !geometry_upload_error && base->initialized) {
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
    for (auto* surface : layer_surfaces)
        if (surface) SDL_ReleaseGPUTexture(device, surface);
    layer_surfaces.clear();
    if (layer_error || stencil_pass_error || geometry_upload_error) {
        // The host may discard this frame, including the copies for any mask handles kept alive by callers.
        for (const auto& mask : mask_surfaces) mask->usable = false;
    }
    mask_surfaces.clear();
    if (alias_scratch.texture) SDL_ReleaseGPUTexture(device, alias_scratch.texture);
    alias_scratch = {};
    if (color_scratch.texture) SDL_ReleaseGPUTexture(device, color_scratch.texture);
    color_scratch = {};
    if (shadow_scratch.texture) SDL_ReleaseGPUTexture(device, shadow_scratch.texture);
    shadow_scratch = {};
    playing_layer = nullptr;
    frame_layers.clear();
    layer_stack.clear();
}

void RenderInterface_SDL_GPU::ReleaseFailedFrameResources() {
    // Capture copies and geometry uploads recorded in a failed frame may never be submitted.
    if (captured_layer_texture) Rml::ReleaseTextures(this);
    Rml::ReleaseCompiledGeometry(this);
    for (auto& command : commands) command->Update(*this);
    commands.clear();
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
    if (!from || !to) {
        layer_error = true;
        return;
    }
    FilterList retained;
    retained.reserve(filters.size());
    for (const auto handle : filters) {
        const auto iterator = layer_filters.find(handle);
        if (iterator == layer_filters.end()) {
            layer_error = true;
            return;
        }
        retained.push_back(iterator->second);
    }
    commands.push_back(Rml::MakeUnique<LayerCompositeCommand>(from, to, mode, std::move(retained)));
}

void RenderInterface_SDL_GPU::DrawLayerComposite(Layer* from, Layer* to, BlendMode mode, const FilterList& filters) {
    if (layer_error || stencil_pass_error || geometry_upload_error || (clip_enabled && (clip_reference == 0 || clip_reference > 255))) return;
    auto* previous = playing_layer;
    if (!EnsureLayerInitialized(from) || !to->texture) {
        layer_error = true;
        SelectLayer(previous);
        return;
    }
    auto* input = from->texture;
    if (from == to || !filters.empty()) {
        // Copy to a separate color attachment before sampling the output or applying a filter.
        if (!alias_scratch.texture) alias_scratch.texture = CreateLayerTexture(swapchain_width, swapchain_height);
        const SDL_Rect full_target{0, 0, static_cast<int>(swapchain_width), static_cast<int>(swapchain_height)};
        if (alias_scratch.texture) {
            CopyLayerTexture(from, alias_scratch.texture, full_target);
            alias_scratch.initialized = !layer_error;
        }
        else {
            layer_error = true;
        }
        input = alias_scratch.texture;

        if (!layer_error && !filters.empty()) ApplyLayerFilters(filters, input);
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

void RenderInterface_SDL_GPU::ApplyLayerFilters(const FilterList& filters, SDL_GPUTexture*& input) {
    const auto matrix = transform;
    const auto original_scissor = scissor;
    const auto original_clip = clip_enabled;
    transform = proj;
    scissor = {0, 0, static_cast<int>(swapchain_width), static_cast<int>(swapchain_height)};
    clip_enabled = false;

    const auto full_target = scissor;
    const auto clip_axis = [](int offset, int64_t extent, int limit) {
        return static_cast<int>(std::clamp(int64_t(offset) + extent, int64_t(0), int64_t(limit)));
    };
    SDL_Rect bounds{clip_axis(original_scissor.x, 0, full_target.w), clip_axis(original_scissor.y, 0, full_target.h), 0, 0};
    bounds.w = clip_axis(original_scissor.x, original_scissor.w, full_target.w) - bounds.x;
    bounds.h = clip_axis(original_scissor.y, original_scissor.h, full_target.h) - bounds.y;

    Layer* scratch = &alias_scratch;
    for (const auto& filter : filters) {
        auto* next = scratch == &alias_scratch ? &color_scratch : &alias_scratch;
        if (const auto& spatial = filter->spatial) {
            if (bounds.w <= 0 || bounds.h <= 0) continue;
            scratch = ApplySpatialFilter(*scratch, *next, bounds, *spatial);
            scissor = full_target;
            if (layer_error) break;
            continue;
        }
        if (const auto& color = filter->color_transform) {
            // Each color transform samples the previous result and fully replaces a separate target.
            if (!next->texture) next->texture = CreateLayerTexture(swapchain_width, swapchain_height);
            if (!next->texture) {
                layer_error = true;
                break;
            }
            SelectLayer(next);
            if (!BeginRenderPass()) {
                layer_error = true;
                break;
            }
            SDL_PushGPUFragmentUniformData(command_buffer, 0, &*color, sizeof(*color));
            if (!DrawGeometry(layer_quad, {}, reinterpret_cast<TextureHandle>(scratch->texture), color_transform_pipeline, 0)) {
                layer_error = true;
                break;
            }
            scratch = next;
            continue;
        }

        const auto& mask = filter->mask;
        if (mask && (!mask->usable || mask->width != swapchain_width || mask->height != swapchain_height)) {
            layer_error = true;
            break;
        }
        SelectLayer(scratch);
        const auto pipeline = mask ? mask_filter_pipeline : opacity_filter_pipeline;
        const auto texture = reinterpret_cast<TextureHandle>(mask ? mask->texture : nullptr);
        if (!DrawGeometry(layer_quad, {}, texture, pipeline, 0, filter->opacity)) {
            layer_error = true;
            break;
        }
    }

    input = scratch->texture;
    transform = matrix;
    scissor = original_scissor;
    clip_enabled = original_clip;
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
    if (!texture) {
        layer_error = true;
        return 0;
    }
    try { commands.push_back(Rml::MakeUnique<LayerCaptureCommand>(layer_stack.back(), texture, region)); }
    catch (...) { SDL_ReleaseGPUTexture(device, texture); throw; }
    captured_layer_texture = true;
    return reinterpret_cast<TextureHandle>(texture);
}

CompiledFilterHandle RenderInterface_SDL_GPU::RegisterFilter(Rml::SharedPtr<LayerFilter> filter) {
    const auto handle = reinterpret_cast<CompiledFilterHandle>(filter.get());
    layer_filters.emplace(handle, std::move(filter));
    return handle;
}

CompiledFilterHandle RenderInterface_SDL_GPU::CompileFilter(const String& name, const Dictionary& parameters) {
    if (!layers_enabled) return 0;
    if (name == "blur" || name == "drop-shadow") {
        const auto sigma = Rml::Get(parameters, "sigma", name == "blur" ? 1.f : 0.f);
        if (!std::isfinite(sigma)) return 0;
        // The GL3 implementation reaches sigma 3 at the tenth downscale level.
        SdlGpuSpatialFilter effect;
        effect.sigma = std::clamp(sigma, 0.f, 3.f * (1 << 10));
        if (name == "drop-shadow") {
            const auto offset = Rml::Get(parameters, "offset", Vector2f(0.f));
            if (!std::isfinite(offset.x) || !std::isfinite(offset.y)) return 0;
            const auto color = Rml::Get(parameters, "color", Colourb()).ToPremultiplied();
            const auto normalize = [](byte channel) { return static_cast<float>(channel) / 255.f; };
            effect.shadow = SdlGpuShadow{offset, {normalize(color.red), normalize(color.green), normalize(color.blue), normalize(color.alpha)}};
        }
        auto filter = std::make_shared<LayerFilter>();
        filter->spatial = effect;
        return RegisterFilter(std::move(filter));
    }

    const auto value = Rml::Get(parameters, "value", 1.f);
    if (!std::isfinite(value)) return 0;
    auto filter = std::make_shared<LayerFilter>();
    if (name == "opacity")
        filter->opacity = std::clamp(value, 0.f, 1.f);
    else {
        filter->color_transform = MakeColorTransform(name, value);
        if (!filter->color_transform) return 0;
    }
    return RegisterFilter(std::move(filter));
}

Rml::SharedPtr<RenderInterface_SDL_GPU::MaskSurface> RenderInterface_SDL_GPU::AcquireMaskSurface() {
    for (const auto& mask : mask_surfaces) {
        if (mask->available) {
            mask->available = false;
            return mask;
        }
    }

    auto mask = std::make_shared<MaskSurface>();
    mask->device = device;
    mask->width = swapchain_width;
    mask->height = swapchain_height;
    mask->texture = CreateLayerTexture(mask->width, mask->height);
    if (!mask->texture) return {};
    mask_surfaces.push_back(mask);
    return mask;
}

CompiledFilterHandle RenderInterface_SDL_GPU::SaveLayerAsMaskImage() {
    if (layer_stack.empty() || layer_error || geometry_upload_error) return 0;
    auto filter = std::make_shared<LayerFilter>();
    filter->mask = AcquireMaskSurface();
    if (!filter->mask) {
        layer_error = true;
        return 0;
    }
    auto capture = Rml::MakeUnique<LayerMaskCaptureCommand>(layer_stack.back(), filter);
    const auto handle = RegisterFilter(filter);
    try {
        commands.push_back(std::move(capture));
    } catch (...) {
        ReleaseFilter(handle);
        throw;
    }
    return handle;
}

void RenderInterface_SDL_GPU::ReleaseFilter(CompiledFilterHandle handle) {
    const auto iterator = layer_filters.find(handle);
    if (iterator == layer_filters.end()) return;
    if (const auto& mask = iterator->second->mask) {
        // Later captures in this frame play after all queued uses of the released handle.
        // Old-frame surfaces never reenter this frame's pool.
        mask->available = true;
    }
    layer_filters.erase(iterator);
}
