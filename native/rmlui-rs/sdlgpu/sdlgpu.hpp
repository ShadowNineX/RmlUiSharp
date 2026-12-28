#pragma once

#include "RmlUi_Renderer_SDL_GPU.h"

#if defined(_WIN32)
#define SHARP_SDLGPU_EXPORT extern "C" __declspec(dllexport)
#else
#define SHARP_SDLGPU_EXPORT extern "C" __attribute__((visibility("default")))
#endif

// The pointer returned across the ABI is the Rml::RenderInterface base pointer.
class SharpSdlGpu final : public RenderInterface_SDL_GPU {
public:
    using RenderInterface_SDL_GPU::RenderInterface_SDL_GPU;
};

static SDL_GPUTextureFormat sharp_sdlgpu_stencil_format(SDL_GPUDevice* device) {
    for (auto format : {SDL_GPU_TEXTUREFORMAT_D24_UNORM_S8_UINT, SDL_GPU_TEXTUREFORMAT_D32_FLOAT_S8_UINT}) {
        if (SDL_GPUTextureSupportsFormat(device, format, SDL_GPU_TEXTURETYPE_2D, SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET))
            return format;
    }
    return SDL_GPU_TEXTUREFORMAT_INVALID;
}

SHARP_SDLGPU_EXPORT Rml::RenderInterface* sharp_sdlgpu_create(SDL_GPUDevice* device, SDL_Window* window) noexcept {
    if (!device || !window) return nullptr;
    try { return new SharpSdlGpu(device, window); }
    catch (...) { return nullptr; }
}

SHARP_SDLGPU_EXPORT Rml::RenderInterface* sharp_sdlgpu_create_with_clip_masks(SDL_GPUDevice* device, SDL_Window* window) noexcept {
    if (!device || !window) return nullptr;
    try {
        const auto format = sharp_sdlgpu_stencil_format(device);
        return format != SDL_GPU_TEXTUREFORMAT_INVALID ? new SharpSdlGpu(device, window, format) : nullptr;
    } catch (...) { return nullptr; }
}

SHARP_SDLGPU_EXPORT Rml::RenderInterface* sharp_sdlgpu_create_with_layers(SDL_GPUDevice* device, SDL_Window* window, int enable_stencil) noexcept {
    if (!device || !window) return nullptr;
    const auto color_format = SDL_GetGPUSwapchainTextureFormat(device, window);
    if (!SDL_GPUTextureSupportsFormat(device, color_format, SDL_GPU_TEXTURETYPE_2D,
        SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER)) return nullptr;
    try {
        const auto format = enable_stencil ? sharp_sdlgpu_stencil_format(device) : SDL_GPU_TEXTUREFORMAT_INVALID;
        if (enable_stencil && format == SDL_GPU_TEXTUREFORMAT_INVALID) return nullptr;
        return new SharpSdlGpu(device, window, format, true);
    } catch (...) { return nullptr; }
}

SHARP_SDLGPU_EXPORT void sharp_sdlgpu_destroy(Rml::RenderInterface* renderer) noexcept {
    if (!renderer) return;
    auto* value = static_cast<SharpSdlGpu*>(renderer);
    try { value->Shutdown(); } catch (...) { }
    delete value;
}

SHARP_SDLGPU_EXPORT int sharp_sdlgpu_begin(Rml::RenderInterface* renderer, SDL_GPUCommandBuffer* command,
    SDL_GPUTexture* target, uint32_t width, uint32_t height) noexcept {
    try { static_cast<SharpSdlGpu*>(renderer)->BeginFrame(command, target, width, height); return 1; }
    catch (...) { return 0; }
}

SHARP_SDLGPU_EXPORT int sharp_sdlgpu_end(Rml::RenderInterface* renderer) noexcept {
    try { static_cast<SharpSdlGpu*>(renderer)->EndFrame(); return 1; }
    catch (...) { return 0; }
}
