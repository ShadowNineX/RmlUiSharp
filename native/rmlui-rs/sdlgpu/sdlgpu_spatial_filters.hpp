#pragma once

static std::array<float, 4> SpatialBounds(SDL_Rect rect) {
    return {static_cast<float>(rect.x), static_cast<float>(rect.y),
        static_cast<float>(rect.x + rect.w), static_cast<float>(rect.y + rect.h)};
}

bool RenderInterface_SDL_GPU::DrawSpatialPass(Layer& source, Layer& destination, SDL_Rect output,
    const SdlGpuSpatialUniform& uniform) {
    if (!destination.texture) destination.texture = CreateLayerTexture(swapchain_width, swapchain_height);
    if (!destination.texture) {
        layer_error = true;
        return false;
    }
    SelectLayer(&destination);
    if (!BeginRenderPass()) {
        layer_error = true;
        return false;
    }
    SDL_PushGPUFragmentUniformData(command_buffer, 0, &uniform, sizeof(uniform));
    scissor = output;
    if (!DrawGeometry(layer_quad, {}, reinterpret_cast<TextureHandle>(source.texture), spatial_filter_pipeline, 0)) {
        layer_error = true;
        return false;
    }
    return true;
}

RenderInterface_SDL_GPU::Layer* RenderInterface_SDL_GPU::BlurLayer(Layer& source, Layer& temp, SDL_Rect bounds, float sigma) {
    if (sigma < 0.1f) return &source;

    auto* input = &source;
    auto* output = &temp;
    auto reduced = bounds;
    int factor = 1;
    SdlGpuSpatialUniform uniform{};
    uniform.control[0] = static_cast<float>(SdlGpuSpatialOperation::Downscale);
    // As in RmlUi GL3, halve the active scissor until the seven-tap kernel can use a small sigma.
    while (sigma >= 3.f && factor < (1 << 10)) {
        const int right = (reduced.x + reduced.w) / 2;
        const int bottom = (reduced.y + reduced.h) / 2;
        const int left = (reduced.x + 1) / 2;
        const int top = (reduced.y + 1) / 2;
        if (right <= left || bottom <= top) break;

        const SDL_Rect half{left, top, right - left, bottom - top};
        uniform.bounds = SpatialBounds(reduced);
        if (!DrawSpatialPass(*input, *output, half, uniform)) return input;
        std::swap(input, output);
        reduced = half;
        sigma *= 0.5f;
        factor *= 2;
    }

    sigma = std::min(sigma, 3.f);
    float normalization = 1.f;
    uniform.weights[0] = 1.f;
    for (size_t i = 1; i < uniform.weights.size(); ++i) {
        const float distance = static_cast<float>(i) / sigma;
        uniform.weights[i] = std::exp(-0.5f * distance * distance);
        normalization += 2.f * uniform.weights[i];
    }
    for (float& weight : uniform.weights) weight /= normalization;

    uniform.bounds = SpatialBounds(reduced);
    uniform.control = {static_cast<float>(SdlGpuSpatialOperation::Blur), 0.f, 1.f, 0.f};
    if (!DrawSpatialPass(*input, *output, reduced, uniform)) return input;
    std::swap(input, output);
    uniform.control = {static_cast<float>(SdlGpuSpatialOperation::Blur), 1.f, 0.f, 0.f};
    if (!DrawSpatialPass(*input, *output, reduced, uniform)) return input;
    std::swap(input, output);

    if (factor != 1) {
        uniform.destination = SpatialBounds(bounds);
        uniform.control = {static_cast<float>(SdlGpuSpatialOperation::Upscale), 0.f, 0.f, static_cast<float>(factor)};
        if (!DrawSpatialPass(*input, *output, bounds, uniform)) return input;
        input = output;
    }
    return input;
}

RenderInterface_SDL_GPU::Layer* RenderInterface_SDL_GPU::ApplySpatialFilter(Layer& source, Layer& temp, SDL_Rect bounds,
    const SdlGpuSpatialFilter& filter) {
    if (!filter.shadow) return BlurLayer(source, temp, bounds, filter.sigma);

    const auto& shadow = *filter.shadow;
    // Very large finite offsets have no overlap with the input, even after the bounded blur.
    if (shadow.color[3] == 0.f || std::abs(shadow.offset.x) >= static_cast<float>(bounds.w) ||
        std::abs(shadow.offset.y) >= static_cast<float>(bounds.h)) return &source;

    SdlGpuSpatialUniform uniform{};
    uniform.bounds = SpatialBounds(bounds);
    uniform.control = {static_cast<float>(SdlGpuSpatialOperation::Shadow), shadow.offset.x, shadow.offset.y, 0.f};
    uniform.shadow_color = shadow.color;
    if (!DrawSpatialPass(source, temp, bounds, uniform)) return &source;
    // A previous shadow pass may have left the source in the third scratch target.
    auto* blur_temp = &shadow_scratch;
    if (&source == blur_temp || &temp == blur_temp)
        blur_temp = (&source == &alias_scratch || &temp == &alias_scratch) ? &color_scratch : &alias_scratch;
    auto* result = filter.sigma < 0.5f ? &temp : BlurLayer(temp, *blur_temp, bounds, filter.sigma);
    if (layer_error) return &source;

    SelectLayer(result);
    scissor = bounds;
    if (!DrawGeometry(layer_quad, {}, reinterpret_cast<TextureHandle>(source.texture), texture_pipeline, 0)) {
        layer_error = true;
        return &source;
    }
    return result;
}
