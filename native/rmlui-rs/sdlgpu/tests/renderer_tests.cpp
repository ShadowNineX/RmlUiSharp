#include "RmlUi_Renderer_SDL_GPU.h"
#include <RmlUi/Core.h>
#include <RmlUi/Core/Dictionary.h>
#include <RmlUi/Core/DecorationTypes.h>
#include <RmlUi/Core/SystemInterface.h>
#include <algorithm>
#include <array>
#include <cmath>
#include <SDL3/SDL.h>
#include <cstdio>
#include <cstdlib>
#include <initializer_list>
#include <limits>

extern "C" Rml::RenderInterface* sharp_sdlgpu_create(SDL_GPUDevice*, SDL_Window*) noexcept;
extern "C" Rml::RenderInterface* sharp_sdlgpu_create_with_clip_masks(SDL_GPUDevice*, SDL_Window*) noexcept;
extern "C" Rml::RenderInterface* sharp_sdlgpu_create_with_layers(SDL_GPUDevice*, SDL_Window*, int) noexcept;
extern "C" void sharp_sdlgpu_destroy(Rml::RenderInterface*) noexcept;
extern "C" int sharp_sdlgpu_begin(Rml::RenderInterface*, SDL_GPUCommandBuffer*, SDL_GPUTexture*, uint32_t, uint32_t) noexcept;
extern "C" int sharp_sdlgpu_end(Rml::RenderInterface*) noexcept;

struct SdlGpuRendererTestAccess {
    static size_t MaskSurfaceCount(Rml::RenderInterface* renderer) {
        return static_cast<RenderInterface_SDL_GPU*>(renderer)->mask_surfaces.size();
    }

    static Rml::CompiledGeometryHandle CompileWithoutCommandBuffer(Rml::RenderInterface* renderer,
        Rml::Span<const Rml::Vertex> vertices, Rml::Span<const int> indices) {
        auto* backend = static_cast<RenderInterface_SDL_GPU*>(renderer);
        if (backend->copy_pass) {
            SDL_EndGPUCopyPass(backend->copy_pass);
            backend->copy_pass = nullptr;
        }
        auto* command = backend->command_buffer;
        backend->command_buffer = nullptr;
        const auto result = renderer->CompileGeometry(vertices, indices);
        backend->command_buffer = command;
        return result;
    }
};

namespace {
constexpr uint32_t Size = 32;
constexpr uint32_t PitchPixels = 64;

void Require(bool condition, const char* message) {
    if (condition) return;
    std::fprintf(stderr, "%s: %s\n", message, SDL_GetError());
    std::exit(EXIT_FAILURE);
}

int SkipMetal(const char* operation) {
    std::fprintf(stderr, "SKIP: SDL GPU Metal %s unavailable: %s\n", operation, SDL_GetError());
    return 77;
}

SDL_GPUCommandBuffer* ClearHost(SDL_GPUDevice* device, SDL_GPUTexture* target) {
    auto* command = SDL_AcquireGPUCommandBuffer(device);
    Require(command, "Acquire command buffer");
    SDL_GPUColorTargetInfo color{};
    color.texture = target;
    color.clear_color = {1, 0, 1, 1};
    color.load_op = SDL_GPU_LOADOP_CLEAR;
    color.store_op = SDL_GPU_STOREOP_STORE;
    auto* clear_pass = SDL_BeginGPURenderPass(command, &color, 1, nullptr);
    Require(clear_pass, "Clear host color target");
    SDL_EndGPURenderPass(clear_pass);
    return command;
}

void ReadPixels(SDL_GPUDevice* device, SDL_GPUCommandBuffer* command, SDL_GPUTexture* target, SDL_GPUTransferBuffer* transfer) {
    auto* copy = SDL_BeginGPUCopyPass(command);
    Require(copy, "Begin readback after the renderer drains all passes");
    const SDL_GPUTextureRegion source{target, 0, 0, 0, 0, 0, Size, Size, 1};
    const SDL_GPUTextureTransferInfo destination{transfer, 0, PitchPixels, Size};
    SDL_DownloadFromGPUTexture(copy, &source, &destination);
    SDL_EndGPUCopyPass(copy);
    Require(SDL_SubmitGPUCommandBuffer(command), "Submit UI frame");
    Require(SDL_WaitForGPUIdle(device), "Wait for readback");
}

void TestFrame(SDL_GPUDevice* device, SDL_GPUTexture* target, SDL_GPUTransferBuffer* transfer,
    Rml::RenderInterface* renderer, bool invalid_inverse, bool upload_failure = false) {
    auto* command = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, command, target, Size, Size), "Begin UI frame");
    const Rml::ColourbPremultiplied green(0, 255, 0, 255);
    const Rml::Vertex quad[] = {{{0, 0}, green, {}}, {{Size, 0}, green, {}},
        {{Size, Size}, green, {}}, {{0, Size}, green, {}}};
    const int indices[] = {0, 1, 2, 0, 2, 3};
    const auto geometry = renderer->CompileGeometry({quad, 4}, {indices, 6});
    Require(geometry != 0, "Compile full-frame quad");
    renderer->EnableClipMask(true);
    if (invalid_inverse)
        renderer->RenderToClipMask(Rml::ClipMaskOperation::SetInverse, 0, {});
    else
        renderer->RenderToClipMask(Rml::ClipMaskOperation::Set, geometry, {});
    if (upload_failure) {
        // This is the native error path when RmlUi cannot compile a subsequent clip and omits its mask callback.
        Require(SdlGpuRendererTestAccess::CompileWithoutCommandBuffer(renderer, {quad, 4}, {indices, 6}) == 0,
            "SDL rejects a geometry upload without a recording command buffer");
    }
    renderer->RenderGeometry(geometry, {}, 0);
    renderer->ReleaseGeometry(geometry);
    const bool fail_closed = invalid_inverse || upload_failure;
    Require(sharp_sdlgpu_end(renderer) == (fail_closed ? 0 : 1), "EndFrame reports the mask or upload result");

    ReadPixels(device, command, target, transfer);
    const auto* pixels = static_cast<const uint8_t*>(SDL_MapGPUTransferBuffer(device, transfer, false));
    Require(pixels, "Map readback");
    for (uint32_t y = 0; y < Size; ++y) {
        for (uint32_t x = 0; x < Size; ++x) {
            const auto* pixel = pixels + (y * PitchPixels + x) * 4;
            const auto red_blue = fail_closed ? 255 : 0;
            const auto green_value = fail_closed ? 0 : 255;
            Require(pixel[0] == red_blue && pixel[1] == green_value && pixel[2] == red_blue && pixel[3] == 255,
                fail_closed ? "Invalid clip or upload preserves all host pixels" : "Next frame recovers with a valid mask");
        }
    }
    SDL_UnmapGPUTransferBuffer(device, transfer);
}

void TestSiblingLayers(SDL_GPUDevice* device, SDL_GPUTexture* target, SDL_GPUTransferBuffer* transfer,
    Rml::RenderInterface* renderer) {
    auto* command = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, command, target, Size, Size), "Begin frame with sibling layers");
    const Rml::ColourbPremultiplied green(0, 255, 0, 255);
    const Rml::ColourbPremultiplied white(255, 255, 255, 255);
    const Rml::Vertex large[] = {{{0, 0}, green, {}}, {{Size, 0}, green, {}},
        {{Size, Size}, green, {}}, {{0, Size}, green, {}}};
    const Rml::Vertex small[] = {{{0, 0}, white, {0, 0}}, {{8, 0}, white, {1, 0}},
        {{8, 8}, white, {1, 1}}, {{0, 8}, white, {0, 1}}};
    const int indices[] = {0, 1, 2, 0, 2, 3};
    const auto fill = renderer->CompileGeometry({large, 4}, {indices, 6});
    const auto captured_quad = renderer->CompileGeometry({small, 4}, {indices, 6});
    Require(fill != 0 && captured_quad != 0, "Compile sibling test geometry");
    Rml::TextureHandle capture = 0;
    for (int i = 0; i < 64; ++i) {
        const auto filled = renderer->PushLayer();
        Require(filled != 0, "Push filled sibling");
        renderer->RenderGeometry(fill, {}, 0);
        if (i == 0) capture = renderer->SaveLayerAsTexture();
        renderer->PopLayer();

        const auto empty = renderer->PushLayer();
        Require(empty != 0 && empty != filled, "Push a distinct empty sibling");
        renderer->CompositeLayers(empty, 0, Rml::BlendMode::Replace, {});
        renderer->PopLayer();
    }
    Require(capture != 0, "Capture the first sibling before target reuse");
    renderer->RenderGeometry(captured_quad, {}, capture);
    renderer->ReleaseTexture(capture);
    renderer->ReleaseGeometry(fill);
    renderer->ReleaseGeometry(captured_quad);
    Require(sharp_sdlgpu_end(renderer) == 1, "End sibling layers frame");

    ReadPixels(device, command, target, transfer);
    const auto* pixels = static_cast<const uint8_t*>(SDL_MapGPUTransferBuffer(device, transfer, false));
    Require(pixels, "Map sibling layer readback");
    Require(pixels[(4 * PitchPixels + 4) * 4 + 1] == 255, "Capture survives reuse by later siblings");
    Require(pixels[(16 * PitchPixels + 16) * 4 + 1] == 0, "Reuse clears prior pixels in an empty sibling");
    SDL_UnmapGPUTransferBuffer(device, transfer);
}

void TestSequentialMasks(SDL_GPUDevice* device, SDL_GPUTexture* target, SDL_GPUTransferBuffer* transfer,
    Rml::RenderInterface* renderer) {
    constexpr uint32_t Tile = 4;
    const Rml::ColourbPremultiplied green(0, 255, 0, 255);
    const Rml::ColourbPremultiplied white(255, 255, 255, 255);
    const Rml::Vertex large[] = {{{0, 0}, green, {}}, {{Size, 0}, green, {}},
        {{Size, Size}, green, {}}, {{0, Size}, green, {}}};
    const Rml::Vertex tile[] = {{{0, 0}, white, {}}, {{Tile, 0}, white, {}},
        {{Tile, Tile}, white, {}}, {{0, Tile}, white, {}}};
    const int indices[] = {0, 1, 2, 0, 2, 3};
    Rml::CompiledFilterHandle retained = 0;
    for (bool next_frame : {false, true}) {
        auto* command = ClearHost(device, target);
        Require(sharp_sdlgpu_begin(renderer, command, target, Size, Size), "Begin frame with sequential masks");
        const auto fill = renderer->CompileGeometry({large, 4}, {indices, 6});
        const auto shape = renderer->CompileGeometry({tile, 4}, {indices, 6});
        Require(fill && shape, "Compile mask test geometry");
        Require(SdlGpuRendererTestAccess::MaskSurfaceCount(renderer) == 0, "Start with an empty frame mask pool");
        if (!next_frame) {
            renderer->PushLayer();
            renderer->RenderGeometry(shape, {}, 0);
            retained = renderer->SaveLayerAsMaskImage();
            Require(retained != 0, "Retain a mask across frames");
            renderer->PopLayer();
        }

        const auto solid = renderer->PushLayer();
        renderer->RenderGeometry(fill, {}, 0);
        for (uint32_t y = 0; y < Size; y += Tile) {
            for (uint32_t x = 0; x < Size; x += Tile) {
                renderer->PushLayer();
                if (((x / Tile + y / Tile) % 2 == 0) != next_frame)
                    renderer->RenderGeometry(shape, {static_cast<float>(x), static_cast<float>(y)}, 0);
                const auto mask = renderer->SaveLayerAsMaskImage();
                Require(mask != 0 && mask != retained, "Capture a distinct logical mask");
                renderer->PopLayer();
                renderer->CompositeLayers(solid, 0, Rml::BlendMode::Blend, {&mask, 1});
                renderer->ReleaseFilter(mask);
            }
        }
        Require(SdlGpuRendererTestAccess::MaskSurfaceCount(renderer) == (next_frame ? 1u : 2u),
            "64 sibling masks reuse one surface plus any live mask captured in this frame");
        renderer->CompositeLayers(solid, 0, Rml::BlendMode::Blend, {&retained, 1});
        if (next_frame) renderer->ReleaseFilter(retained);
        renderer->PopLayer();
        renderer->ReleaseGeometry(fill);
        renderer->ReleaseGeometry(shape);
        Require(sharp_sdlgpu_end(renderer) == 1, "End sequential mask frame");
        ReadPixels(device, command, target, transfer);
        const auto* pixels = static_cast<const uint8_t*>(SDL_MapGPUTransferBuffer(device, transfer, false));
        Require(pixels, "Map sequential mask readback");
        for (uint32_t y = 1; y < Size; y += Tile) {
            for (uint32_t x = 1; x < Size; x += Tile) {
                const bool checker = ((x / Tile + y / Tile) % 2 == 0) != next_frame;
                const bool top_left = x < Tile && y < Tile;
                Require(pixels[(y * PitchPixels + x) * 4 + 1] == (checker || top_left ? 255 : 0),
                    "Sequential masks keep checkerboard polarity and an independently retained corner");
            }
        }
        SDL_UnmapGPUTransferBuffer(device, transfer);
    }
}

void TestCanceledMask(SDL_GPUDevice* device, SDL_GPUTexture* target, Rml::RenderInterface* renderer) {
    auto* failed = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, failed, target, Size, Size), "Begin frame with a mask capture");
    const auto mask = renderer->SaveLayerAsMaskImage();
    Require(mask != 0, "Capture a mask before the frame fails");
    const Rml::CompiledFilterHandle invalid_filter = 1;
    renderer->CompositeLayers(0, 0, Rml::BlendMode::Replace, {&invalid_filter, 1});
    Require(sharp_sdlgpu_end(renderer) == 0, "Reject the original frame");
    Require(SDL_CancelGPUCommandBuffer(failed), "Cancel the mask capture");

    auto* retry = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, retry, target, Size, Size), "Begin after canceling a mask capture");
    renderer->CompositeLayers(0, 0, Rml::BlendMode::Replace, {&mask, 1});
    renderer->ReleaseFilter(mask);
    Require(sharp_sdlgpu_end(renderer) == 0, "Reject a retained mask from a failed frame");
    Require(SDL_CancelGPUCommandBuffer(retry), "Cancel the retry");
}

void TestColorTransforms(SDL_GPUDevice* device, SDL_GPUTexture* target, SDL_GPUTransferBuffer* transfer,
    SDL_GPUTextureFormat format, Rml::RenderInterface* renderer) {
    Rml::SetRenderInterface(renderer);
    Require(Rml::Initialise(), "Initialize RmlUi color transforms");
    auto* context = Rml::CreateContext("sdl-color-transform", {Size, Size}, renderer);
    Require(context, "Create color transform context");
    auto* document = context->LoadDocumentFromMemory(R"RML(<rml><head><style>
        body {margin:0}
        div {position:absolute; width:4px; height:8px; background-color:#00ff0080;}
        #brightness {left:0px; filter:brightness(0.5);}
        #contrast {left:4px; filter:contrast(0);}
        #invert {left:8px; filter:invert(1);}
        #grayscale {left:12px; filter:grayscale(1);}
        #sepia {left:16px; filter:sepia(1);}
        #hue {left:20px; filter:hue-rotate(180deg);}
        #saturate {left:24px; filter:saturate(0);}
        #chain {left:28px; filter:brightness(4) opacity(0.5) brightness(0.25);}
        #masked {left:4px; top:10px; width:24px; filter:brightness(0.5); mask-image:horizontal-gradient(black transparent);}
        </style></head><body>
        <div id="brightness"/><div id="contrast"/><div id="invert"/><div id="grayscale"/>
        <div id="sepia"/><div id="hue"/><div id="saturate"/><div id="chain"/><div id="masked"/>
        </body></rml>)RML");
    Require(document, "Load color transform RML");
    document->Show();
    context->Update();
    auto* command = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, command, target, Size, Size), "Begin color transform frame");
    context->Render();
    Require(sharp_sdlgpu_end(renderer) == 1, "End color transform frame");
    ReadPixels(device, command, target, transfer);
    const auto* pixels = static_cast<const uint8_t*>(SDL_MapGPUTransferBuffer(device, transfer, false));
    Require(pixels, "Map color transform readback");

    const bool bgra = format == SDL_GPU_TEXTUREFORMAT_B8G8R8A8_UNORM || format == SDL_GPU_TEXTUREFORMAT_B8G8R8A8_UNORM_SRGB;
    auto assert_pixel = [pixels, bgra](int x, int y, int r, int g, int b, const char* message) {
        const auto* pixel = pixels + (y * PitchPixels + x) * 4;
        const int red = pixel[bgra ? 2 : 0], green = pixel[1], blue = pixel[bgra ? 0 : 2];
        if (std::abs(red - r) > 2 || std::abs(green - g) > 2 || std::abs(blue - b) > 2 || pixel[3] != 255)
            std::fprintf(stderr, "%s expected [%d,%d,%d], actual [%d,%d,%d,%d]\n", message, r, g, b, red, green, blue, pixel[3]);
        Require(std::abs(red - r) <= 2 && std::abs(green - g) <= 2 && std::abs(blue - b) <= 2 && pixel[3] == 255, message);
    };
    assert_pixel(2, 4, 127, 64, 127, "Brightness scales premultiplied green");
    assert_pixel(6, 4, 191, 64, 191, "Contrast scales bias by source alpha");
    assert_pixel(10, 4, 255, 0, 255, "Inversion preserves source alpha");
    assert_pixel(14, 4, 219, 92, 219, "Grayscale uses linear coefficients");
    assert_pixel(18, 4, 225, 88, 195, "Sepia has distinct red and blue");
    assert_pixel(22, 4, 255, 55, 255, "Hue rotation accepts RmlUi angles");
    assert_pixel(26, 4, 219, 92, 219, "Desaturation uses RmlUi coefficients");
    assert_pixel(30, 4, 191, 32, 191, "Color transforms preserve pass clamping and opacity order");
    assert_pixel(6, 14, 140, 57, 140, "Color transform then mask uses the captured alpha");
    assert_pixel(25, 14, 242, 7, 242, "Color transform then mask follows gradient coordinates");
    assert_pixel(3, 14, 255, 0, 255, "Color transforms preserve untouched host pixels");

    SDL_UnmapGPUTransferBuffer(device, transfer);
    Rml::Shutdown();
    Rml::SetRenderInterface(nullptr);
}

void TestRmlGradients(SDL_GPUDevice* device, SDL_GPUTexture* target, SDL_GPUTransferBuffer* transfer,
    Rml::RenderInterface* renderer, bool stencil, bool layers) {
    Rml::SetRenderInterface(renderer);
    Require(Rml::Initialise(), "Initialize RmlUi gradient test");
    auto* context = Rml::CreateContext("sdl-gradients", {Size, Size}, renderer);
    Require(context, "Create gradient context");
    auto* document = context->LoadDocumentFromMemory(R"RML(<rml><head><style>
        body {margin:0}
        .gradient {position:absolute; width:10px; height:12px;}
        #linear {left:0; top:0; decorator:linear-gradient(to right, #000000, #00ff00);}
        #radial {left:10px; top:0; decorator:radial-gradient(circle 5px at center, #00ff00, #000000);}
        #conic {left:20px; top:0; decorator:conic-gradient(from 0deg at center, #000000 0deg, #00ff00 360deg);}
        #repeat-linear {left:0; top:11px; decorator:repeating-linear-gradient(to right, #000000 0%, #00ff00 50%);}
        #repeat-radial {left:10px; top:11px; decorator:repeating-radial-gradient(circle 5px at center, #000000 0%, #00ff00 50%);}
        #repeat-conic {left:20px; top:11px; decorator:repeating-conic-gradient(from 0deg at center, #000000 0deg, #00ff00 180deg);}
        #premult {left:0; top:24px; width:6px; height:8px; opacity:0.5;
             decorator:linear-gradient(to right, #00ff0080, #00ff0080);}
        #clip {position:absolute; left:6px; top:23px; width:20px; height:9px; border-radius:4px; overflow:hidden;}
        #fill {display:block; width:24px; height:9px; decorator:linear-gradient(to right, #00ff00, #00ff00); filter:opacity(0.5);}
        </style></head><body>
        <div class="gradient" id="linear"/><div class="gradient" id="radial"/><div class="gradient" id="conic"/>
        <div class="gradient" id="repeat-linear"/><div class="gradient" id="repeat-radial"/><div class="gradient" id="repeat-conic"/>
        <div class="gradient" id="premult"/><div id="clip"><div id="fill"/></div>
        </body></rml>)RML");
    Require(document, "Load native RML gradient decorators");
    if (!layers) {
        auto* fill = document->GetElementById("fill");
        Require(fill && fill->SetProperty("filter", "none"), "Disable the layer filter for the direct renderer");
    }
    document->Show();
    context->Update();
    auto* command = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, command, target, Size, Size), "Begin frame with gradient decorators");
    context->Render();
    Require(sharp_sdlgpu_end(renderer) == 1, "Complete frame with gradient decorators");
    ReadPixels(device, command, target, transfer);
    const auto* pixels = static_cast<const uint8_t*>(SDL_MapGPUTransferBuffer(device, transfer, false));
    Require(pixels, "Map gradient readback");
    auto g = [pixels](int x, int y) { return pixels[(y * PitchPixels + x) * 4 + 1]; };
    auto near = [](int actual, int expected) { return std::abs(actual - expected) <= 2; };
    std::printf("gradients: linear=%u/%u radial=%u/%u conic=%u/%u repeat-linear=%u/%u repeat-radial=%u/%u/%u repeat-conic=%u/%u premult=%u clip=%u/%u/%u\n",
        g(2, 5), g(7, 5), g(14, 5), g(11, 5), g(27, 5), g(22, 6), g(2, 15), g(7, 15),
        g(14, 16), g(12, 16), g(11, 16), g(27, 16), g(22, 17), g(2, 27), g(6, 23), g(10, 27), g(27, 27));
    Require(near(g(2, 5), 40) && near(g(7, 5), 215), "Linear gradient uses smoothstep interpolation");
    Require(near(g(14, 5), 241) && near(g(11, 5), 53), "Radial gradient normalizes by its radius");
    Require(near(g(27, 5), 31) && near(g(22, 6), 206), "Conic gradient follows RmlUi angular orientation");
    Require(near(g(2, 15), 128) && near(g(7, 15), 128), "Repeating linear restarts at the last stop");
    Require(near(g(14, 16), 50) && near(g(12, 16), 0) && near(g(11, 16), 95), "Repeating radial restarts at each ring");
    Require(near(g(27, 16), 104) && near(g(22, 17), 104), "Repeating conic restarts at each sector");
    const auto* premult = pixels + (27 * PitchPixels + 2) * 4;
    Require(near(premult[1], 64) && near(premult[0], 191) && near(premult[2], 191) && premult[3] == 255,
        "Gradient colors use premultiplied stop and vertex opacity over host pixels");
    if (stencil) {
        Require(g(6, 23) == 0 && g(27, 27) == 0 && near(g(10, 27), layers ? 128 : 255),
            "Gradient respects scissor and rounded stencil clipping inside or outside an offscreen layer");
    }
    SDL_UnmapGPUTransferBuffer(device, transfer);
    Rml::Shutdown();
    Rml::SetRenderInterface(nullptr);
}

void TestGradientArguments(SDL_GPUDevice* device, SDL_GPUTexture* target, SDL_GPUTransferBuffer* transfer,
    Rml::RenderInterface* renderer) {
    const auto number = Rml::Unit::NUMBER;
    const Rml::ColourbPremultiplied black(0, 0, 0, 255), green(0, 255, 0, 255), white(255, 255, 255, 255);
    const Rml::ColorStopList stops{{black, {0.f, number}}, {black, {0.5f, number}}, {green, {0.5f, number}}, {green, {1.f, number}}};
    Rml::Dictionary parameters{{"p1", Rml::Variant(Rml::Vector2f(8.f, 0.f))}, {"color_stop_list", Rml::Variant(stops)}};
    const auto hard = renderer->CompileShader("linear-gradient", parameters);
    Require(hard != 0, "Compile coincident stops");
    auto degenerate = parameters;
    degenerate["p1"] = Rml::Variant(Rml::Vector2f(0.f));
    const auto collapsed = renderer->CompileShader("linear-gradient", degenerate);
    Require(collapsed != 0, "Compile collapsed axis");
    auto repeating = parameters;
    repeating["repeating"] = Rml::Variant(true);
    repeating["color_stop_list"] = Rml::Variant(Rml::ColorStopList{{black, {.5f, number}}, {green, {.5f, number}}});
    const auto zero_period = renderer->CompileShader("linear-gradient", repeating);
    Require(zero_period != 0, "Compile zero-period gradient");
    Rml::ColorStopList many;
    for (int i = 0; i < 17; ++i)
        many.push_back({i == 15 ? green : black, {static_cast<float>(i) / 16.f, number}});
    auto truncated = parameters;
    truncated["color_stop_list"] = Rml::Variant(many);
    auto ellipse = parameters;
    ellipse["radius"] = Rml::Variant(Rml::Vector2f(8.f, 4.f));
    ellipse["color_stop_list"] = Rml::Variant(Rml::ColorStopList{{black, {0.f, number}}, {green, {1.f, number}}});
    const auto radial = renderer->CompileShader("radial-gradient", ellipse);
    Require(radial != 0, "Compile elliptical radial gradient");
    const auto capped = renderer->CompileShader("linear-gradient", truncated);
    Require(capped != 0, "Compile gradient with the pinned first-sixteen-stop behavior");
    const auto infinity = std::numeric_limits<float>::infinity();
    auto invalid = parameters;
    invalid["p1"] = Rml::Variant(Rml::Vector2f(infinity, 0.f));
    invalid["radius"] = Rml::Variant(Rml::Vector2f(-1.f, 0.f));
    invalid["angle"] = Rml::Variant(infinity);
    Require(!renderer->CompileShader("linear-gradient", invalid) && !renderer->CompileShader("radial-gradient", invalid) &&
        !renderer->CompileShader("conic-gradient", invalid), "Reject invalid gradient axes and angles");
    invalid = parameters;
    invalid["color_stop_list"] = Rml::Variant(Rml::ColorStopList{{black, {0.f, Rml::Unit::PX}}});
    Require(!renderer->CompileShader("linear-gradient", invalid) && !renderer->CompileShader("shader", {}), "Reject unresolved stops and unknown shader");
    const Rml::Vertex quad[] = {{{0, 0}, white, {0, 0}}, {{8, 0}, white, {8, 0}},
        {{8, 8}, white, {8, 8}}, {{0, 8}, white, {0, 8}}};
    const int indices[] = {0, 1, 2, 0, 2, 3};
    auto* command = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, command, target, Size, Size), "Begin shader argument frame");
    const auto geometry = renderer->CompileGeometry({quad, 4}, {indices, 6});
    Require(geometry != 0, "Compile argument test geometry");
    renderer->RenderShader(hard, geometry, {}, 0);
    renderer->RenderShader(collapsed, geometry, {8.f, 0.f}, 0);
    renderer->RenderShader(zero_period, geometry, {16.f, 0.f}, 0);
    renderer->RenderShader(capped, geometry, {24.f, 0.f}, 0);
    renderer->RenderShader(radial, geometry, {0.f, 8.f}, 0);
    for (auto handle : {hard, collapsed, zero_period, capped, radial}) renderer->ReleaseShader(handle);
    renderer->ReleaseGeometry(geometry);
    Require(sharp_sdlgpu_end(renderer) == 1, "Queued draws retain released shader records");
    ReadPixels(device, command, target, transfer);
    const auto* pixels = static_cast<const uint8_t*>(SDL_MapGPUTransferBuffer(device, transfer, false));
    Require(pixels, "Map argument test frame");
    auto g = [pixels](int x) { return pixels[(3 * PitchPixels + x) * 4 + 1]; };
    Require(g(3) == 0 && g(4) == 255, "Coincident stops make a hard transition");
    Require(g(11) == 255 && g(19) == 255 && g(31) == 255, "Collapsed and truncated gradients retain the pinned final accepted color");
    const auto horizontal = pixels[(8 * PitchPixels + 3) * 4 + 1];
    const auto vertical = pixels[(11 * PitchPixels + 0) * 4 + 1];
    Require(horizontal >= 105 && horizontal <= 113 && vertical >= 243 && vertical <= 248,
        "An elliptical gradient scales its two axes independently");
    SDL_UnmapGPUTransferBuffer(device, transfer);
}

struct CreationClock : Rml::SystemInterface {
    double elapsed = 0.0;
    double GetElapsedTime() override { return elapsed; }
};

void TestCreationShader(SDL_GPUDevice* device, SDL_GPUTexture* target, SDL_GPUTransferBuffer* transfer,
    Rml::RenderInterface* renderer, bool stencil, bool layers) {
    CreationClock system;
    Rml::SetSystemInterface(&system);
    Rml::SetRenderInterface(renderer);
    Require(Rml::Initialise(), "Initialize RmlUi Creation test");
    auto* context = Rml::CreateContext("sdl-creation", {Size, Size}, renderer);
    Require(context, "Create animated shader context");
    auto* document = context->LoadDocumentFromMemory(R"RML(<rml><head><style>
        body {margin:0}
        #clip {position:absolute; left:5px; top:5px; width:22px; height:22px; border-radius:5px; overflow:hidden;}
        #creation {display:block; width:26px; height:22px; decorator:shader("creation"); filter:opacity(0.5);}
        #singular {position:absolute; left:0; top:0; width:1px; height:1px; decorator:shader("creation");}
        </style></head><body><div id="clip"><div id="creation"/></div><div id="singular"/></body></rml>)RML");
    Require(document, "Load native RML Creation decorator");
    auto* creation = document->GetElementById("creation");
    if (!layers) Require(creation && creation->SetProperty("filter", "none"), "Disable layer filter in direct renderer");
    document->Show();
    context->Update();

    auto render = [&](double elapsed, double at_submission) {
        system.elapsed = elapsed;
        auto* command = ClearHost(device, target);
        Require(sharp_sdlgpu_begin(renderer, command, target, Size, Size), "Begin animated shader frame");
        context->Render();
        system.elapsed = at_submission;
        Require(sharp_sdlgpu_end(renderer) == 1, "Complete animated shader frame");
        ReadPixels(device, command, target, transfer);
        const auto* pixels = static_cast<const uint8_t*>(SDL_MapGPUTransferBuffer(device, transfer, false));
        Require(pixels, "Map animated shader readback");
        std::array<uint8_t, Size * Size * 4> result;
        for (uint32_t y = 0; y < Size; ++y)
            std::copy_n(pixels + y * PitchPixels * 4, Size * 4, result.begin() + y * Size * 4);
        SDL_UnmapGPUTransferBuffer(device, transfer);
        return result;
    };
    const auto first = render(.25, .25);
    const auto queued = render(.25, 1.0);
    const auto animated = render(1.0, 1.0);
    const auto invalid_clock = render(std::numeric_limits<double>::infinity(), 0.0);
    const auto zero = render(0.0, 0.0);
    Require(first == queued, "Creation samples time when RmlUi records the draw");
    Require(first != animated, "Creation animates when the system clock changes");
    Require(invalid_clock == zero, "Creation falls back safely for a nonfinite clock");

    auto channel = [](const auto& pixels, int x, int y, int c) { return pixels[(y * Size + x) * 4 + c]; };
    const double uv_x = 4.5 / 26.0, uv_y = 4.5 / 22.0;
    const double x = (uv_x - .5) * (26.0 / 22.0), y = uv_y - .5;
    const double radius = std::sqrt(x*x + y*y);
    const double phase = .25 + .07;
    const double bend = (std::sin(phase) + 1.0) * std::abs(std::sin(radius * 9.0 - 2.0 * phase));
    const double u = uv_x + x / radius * bend, v = uv_y + y / radius * bend;
    const double wrapped_x = u - std::floor(u) - .5, wrapped_y = v - std::floor(v) - .5;
    double expected = std::clamp(.01 / (radius * std::sqrt(wrapped_x*wrapped_x + wrapped_y*wrapped_y)), 0.0, 1.0) * 255.0;
    if (layers) expected *= .5;
    Require(std::abs(channel(first, 9, 9, 1) - expected) < 2.0, "Creation matches the pinned waveform at a known phase and aspect");
    Require(channel(first, 28, 16, 1) == 0 && channel(first, 28, 16, 0) == 255, "Creation preserves host pixels outside scissor");
    if (stencil) Require(channel(first, 5, 5, 1) == 0 && channel(first, 5, 5, 0) == 255,
        "Creation honors the rounded stencil clip");
    Require(channel(first, 0, 0, 3) == 255, "The center singularity preserves output alpha");
    Require(!renderer->CompileShader("shader", {{"value", Rml::Variant(Rml::String("unknown"))},
        {"dimensions", Rml::Variant(Rml::Vector2f(4.f))}}), "Reject unsupported shader names");
    Require(!renderer->CompileShader("shader", {{"value", Rml::Variant(Rml::String("creation"))},
        {"dimensions", Rml::Variant(Rml::Vector2f(0.f))}}), "Reject invalid Creation dimensions");
    Require(!renderer->CompileShader("shader", {{"value", Rml::Variant(Rml::String("creation"))},
        {"dimensions", Rml::Variant(Rml::Vector2f(std::numeric_limits<float>::max(), std::numeric_limits<float>::min()))}}),
        "Reject Creation aspect ratio overflow");

    std::printf("creation: known-phase=%u next-phase=%u clip=%u layer=%d\n",
        channel(first, 9, 9, 1), channel(animated, 9, 9, 1), channel(first, 5, 5, 1), int(layers));
    Rml::Shutdown();
    Rml::SetRenderInterface(nullptr);
    Rml::SetSystemInterface(nullptr);
}

void TestSpatialFilters(SDL_GPUDevice* device, SDL_GPUTexture* target, SDL_GPUTransferBuffer* transfer,
    Rml::RenderInterface* renderer) {
    Rml::SetRenderInterface(renderer);
    Require(Rml::Initialise(), "Initialize RmlUi spatial filters");
    auto* context = Rml::CreateContext("sdl-spatial-filter", {Size, Size}, renderer);
    Require(context, "Create spatial filter context");
    auto* document = context->LoadDocumentFromMemory(R"RML(<rml><head><style>
        body {margin:0}
        div {position:absolute; width:4px; height:4px; background-color:#00ff00;}
        #small {left:5px; top:4px; filter:blur(1px);}
        #large {left:22px; top:5px; filter:blur(4px);}
        #hard {left:4px; top:20px; filter:drop-shadow(#00ff0080 6px 0px 0px);}
        #soft {left:18px; top:20px; background-color:#000000;
             filter:drop-shadow(#00ff00 6px 0px 1px);}
        </style></head><body>
        <div id="small"/><div id="large"/><div id="hard"/><div id="soft"/>
        </body></rml>)RML");
    Require(document, "Load native blur and drop shadow fixture");
    document->Show();
    context->Update();
    auto* command = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, command, target, Size, Size), "Begin frame with native blur and drop shadow");
    context->Render();
    Require(sharp_sdlgpu_end(renderer) == 1, "End blur and drop shadow frame");
    ReadPixels(device, command, target, transfer);
    const auto* pixels = static_cast<const uint8_t*>(SDL_MapGPUTransferBuffer(device, transfer, false));
    Require(pixels, "Map blur and drop shadow readback");
    auto g = [pixels](int x, int y) { return pixels[(y * PitchPixels + x) * 4 + 1]; };
    std::printf("blur center=%u left=%u right=%u far=%u large center=%u large neighbor=%u hard original=%u shadow=%u exterior=%u soft center=%u tail=%u\n",
        g(6,5), g(4,5), g(9,5), g(1,5), g(23,6), g(20,6), g(5,21), g(11,21), g(15,21), g(25,21), g(28,21));
    Require(g(6, 5) >= 210 && g(6, 5) <= 235 && g(4, 5) >= 65 && g(4, 5) <= 79 && g(4, 5) == g(9, 5),
        "Seven-tap blur matches a symmetric finite Gaussian");
    Require(g(1, 5) == 0 && g(23, 6) > g(20, 6) && g(20, 6) > 0, "Downscale and upscale broaden the blur");
    Require(g(5, 21) == 255 && g(11, 21) >= 127 && g(11, 21) <= 128 && g(15, 21) == 0,
        "Hard shadow preserves the source and offsets its premultiplied color");
    Require(g(25, 21) >= 210 && g(25, 21) <= 235 && g(28, 21) >= 65 && g(28, 21) <= 79,
        "Soft shadow blurs the tinted offset alpha");
    Require(pixels[(21 * PitchPixels + 11) * 4] >= 127 && pixels[(21 * PitchPixels + 11) * 4] <= 128,
        "The half-opacity green shadow blends over the existing magenta");
    SDL_UnmapGPUTransferBuffer(device, transfer);

    auto* box = document->GetElementById("small");
    Require(box && box->SetProperty("filter", "drop-shadow(#00ff00 5px 0px 6px) drop-shadow(#00ff00 5px 0px 1px)"),
        "Set consecutive shadows with different downscale levels");
    context->Update();
    command = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, command, target, Size, Size), "Begin frame with consecutive drop shadows");
    context->Render();
    Require(sharp_sdlgpu_end(renderer) == 1, "Consecutive shadows never sample their output attachment");
    ReadPixels(device, command, target, transfer);
    pixels = static_cast<const uint8_t*>(SDL_MapGPUTransferBuffer(device, transfer, false));
    Require(pixels, "Map consecutive-shadow readback");
    Require(pixels[(5 * PitchPixels + 6) * 4 + 1] == 255, "Consecutive shadows preserve the original source");
    const auto second_shadow = pixels[(5 * PitchPixels + 11) * 4 + 1];
    Require(second_shadow >= 210 && second_shadow <= 255, "A second shadow includes the preceding filtered source");
    SDL_UnmapGPUTransferBuffer(device, transfer);
    Rml::Shutdown();
    Rml::SetRenderInterface(nullptr);
}

void TestSpatialBounds(SDL_GPUDevice* device, SDL_GPUTexture* target, SDL_GPUTransferBuffer* transfer,
    Rml::RenderInterface* renderer) {
    auto* command = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, command, target, Size, Size), "Begin bounded spatial filter frame");
    const Rml::ColourbPremultiplied green(0, 255, 0, 255);
    const Rml::Vertex quad[] = {{{0, 0}, green, {}}, {{8, 0}, green, {}},
        {{8, Size}, green, {}}, {{0, Size}, green, {}}};
    const int indices[] = {0, 1, 2, 0, 2, 3};
    const auto geometry = renderer->CompileGeometry({quad, 4}, {indices, 6});
    const auto layer = renderer->PushLayer();
    renderer->RenderGeometry(geometry, {}, 0);
    renderer->EnableScissorRegion(true);
    renderer->SetScissorRegion(Rml::Rectanglei::FromPositionSize({8, 0}, {24, Size}));
    const auto huge = std::numeric_limits<float>::max();
    const auto blur = renderer->CompileFilter("blur", {{"sigma", Rml::Variant(huge)}});
    const auto shadow = renderer->CompileFilter("drop-shadow", {{"sigma", Rml::Variant(1.f)},
        {"offset", Rml::Variant(Rml::Vector2f(huge, -huge))}});
    Require(blur && shadow, "Clamp finite maximum blur without overflow");
    const auto infinity = std::numeric_limits<float>::infinity();
    Require(!renderer->CompileFilter("blur", {{"sigma", Rml::Variant(infinity)}}), "Reject nonfinite sigma");
    Require(!renderer->CompileFilter("drop-shadow", {{"offset", Rml::Variant(Rml::Vector2f(infinity, 0.f))}}),
        "Reject nonfinite shadow offsets");
    const Rml::CompiledFilterHandle filters[] = {blur, shadow};
    renderer->CompositeLayers(layer, 0, Rml::BlendMode::Blend, {filters, 2});
    renderer->ReleaseFilter(blur);
    renderer->ReleaseFilter(shadow);
    renderer->PopLayer();
    renderer->ReleaseGeometry(geometry);
    Require(sharp_sdlgpu_end(renderer) == 1, "End bounded spatial filter frame");
    ReadPixels(device, command, target, transfer);
    const auto* pixels = static_cast<const uint8_t*>(SDL_MapGPUTransferBuffer(device, transfer, false));
    Require(pixels, "Map bounded spatial filter readback");
    for (uint32_t y = 0; y < Size; ++y)
        for (uint32_t x = 0; x < Size; ++x)
            Require(pixels[(y * PitchPixels + x) * 4 + 1] == 0, "Blur cannot sample green pixels outside its scissor");
    SDL_UnmapGPUTransferBuffer(device, transfer);
}

void TestTextureCaptureRecovery(SDL_GPUDevice* device, SDL_GPUTexture* target, SDL_GPUTransferBuffer* transfer,
    Rml::RenderInterface* renderer) {
    Rml::SetRenderInterface(renderer);
    Require(Rml::Initialise(), "Initialize RmlUi");
    auto* context = Rml::CreateContext("sdl-capture-recovery", {Size, Size}, renderer);
    Require(context, "Create capture recovery context");
    auto* document = context->LoadDocumentFromMemory(R"RML(<rml><head><style>
        body {margin:0}
        #box {position:absolute; left:4px; top:4px; width:12px; height:12px; background-color:#000000;
             box-shadow:#00ff00 6px 0px 0px 0px;}
        </style></head><body><div id="box"/></body></rml>)RML");
    Require(document, "Load box-shadow document");
    document->Show();
    context->Update();

    auto* failed = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, failed, target, Size, Size), "Begin frame with box-shadow capture");
    context->Render();
    // Reject the frame after RmlUi cached the returned capture texture.
    const Rml::CompiledFilterHandle invalid_filter = 1;
    renderer->CompositeLayers(0, 0, Rml::BlendMode::Replace, {&invalid_filter, 1});
    Require(sharp_sdlgpu_end(renderer) == 0, "EndFrame rejects the invalid layer command");
    Require(SDL_CancelGPUCommandBuffer(failed), "Cancel the failed frame and its unsubmitted capture");

    auto* recovered = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, recovered, target, Size, Size), "Begin recovery with the same document");
    context->Render();
    Require(sharp_sdlgpu_end(renderer) == 1, "End recovered frame");
    ReadPixels(device, recovered, target, transfer);
    const auto* pixels = static_cast<const uint8_t*>(SDL_MapGPUTransferBuffer(device, transfer, false));
    Require(pixels, "Map box-shadow readback");
    Require(pixels[(9 * PitchPixels + 17) * 4 + 1] == 255, "Recover the cached box-shadow texture");
    SDL_UnmapGPUTransferBuffer(device, transfer);

    auto* box = document->GetElementById("box");
    Require(box && box->SetProperty("box-shadow", "#00ff00 6px 0px 4px 0px"), "Set blurred box shadow");
    context->Update();
    auto* blurred = ClearHost(device, target);
    Require(sharp_sdlgpu_begin(renderer, blurred, target, Size, Size), "Begin blurred box-shadow frame");
    context->Render();
    Require(sharp_sdlgpu_end(renderer) == 1, "Complete capture with blur and inverse stencil");
    ReadPixels(device, blurred, target, transfer);
    pixels = static_cast<const uint8_t*>(SDL_MapGPUTransferBuffer(device, transfer, false));
    Require(pixels, "Map blurred box-shadow readback");
    const auto inside = pixels[(9 * PitchPixels + 5) * 4 + 1];
    const auto near_shadow = pixels[(9 * PitchPixels + 17) * 4 + 1];
    const auto far_shadow = pixels[(9 * PitchPixels + 23) * 4 + 1];
    const auto exterior = pixels[(9 * PitchPixels + 31) * 4 + 1];
    std::printf("blurred box shadow: inside=%u near=%u far=%u exterior=%u\n", inside, near_shadow, far_shadow, exterior);
    Require(inside == 0 && near_shadow > far_shadow && far_shadow > 0 && exterior == 0,
        "Blurred captured shadow falls off beyond source while preserving the original element");
    SDL_UnmapGPUTransferBuffer(device, transfer);
    Rml::Shutdown();
    Rml::SetRenderInterface(nullptr);
}
}

int main(int argc, char** argv) {
    const char* driver = argc > 1 ? argv[1] : nullptr;
    const bool metal_probe = driver && SDL_strcmp(driver, "--metal-if-available") == 0;
    SDL_GPUShaderFormat formats = SDL_GPU_SHADERFORMAT_SPIRV | SDL_GPU_SHADERFORMAT_DXIL | SDL_GPU_SHADERFORMAT_MSL;
    if (metal_probe) {
        driver = "metal";
        formats = SDL_GPU_SHADERFORMAT_MSL;
        bool metal_built = false;
        for (int i = 0; i < SDL_GetNumGPUDrivers(); i++)
            metal_built |= SDL_strcmp(SDL_GetGPUDriver(i), driver) == 0;
        Require(metal_built, "Bundled SDL is missing its Metal backend");
        Require(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, "cocoa", SDL_HINT_OVERRIDE), "Select SDL Cocoa video");
        Require(SDL_SetHintWithPriority(SDL_HINT_GPU_DRIVER, driver, SDL_HINT_OVERRIDE), "Select SDL GPU Metal");
    }

    const bool video = SDL_Init(SDL_INIT_VIDEO);
    if (!video && metal_probe) return SkipMetal("Cocoa video");
    Require(video, "Initialize SDL video");
    auto* window = SDL_CreateWindow("RmlUi SDL GPU renderer tests", Size, Size, SDL_WINDOW_HIDDEN);
    if (!window && metal_probe) {
        const int result = SkipMetal("window");
        SDL_Quit();
        return result;
    }
    Require(window, "Create SDL window");
    auto* device = SDL_CreateGPUDevice(formats, !metal_probe, driver);
    if (!device && metal_probe) {
        const char* error = SDL_GetError();
        if (SDL_strcmp(error, "Failed to create Metal device") == 0 ||
            SDL_strcmp(error, "Device does not meet the hardware requirements for SDL_GPU Metal") == 0) {
            const int result = SkipMetal("device");
            SDL_DestroyWindow(window);
            SDL_Quit();
            return result;
        }
    }
    Require(device, "Create SDL GPU device");
    if (metal_probe) {
        Require(SDL_strcmp(SDL_GetGPUDeviceDriver(device), driver) == 0, "Verify the SDL GPU device uses Metal");
        Require((SDL_GetGPUShaderFormats(device) & SDL_GPU_SHADERFORMAT_MSL) != 0, "Verify Metal source shader support");
    }
    Require(SDL_ClaimWindowForGPUDevice(device, window), "Claim SDL GPU window");

    SDL_GPUTextureCreateInfo texture_info{};
    texture_info.type = SDL_GPU_TEXTURETYPE_2D;
    texture_info.format = SDL_GetGPUSwapchainTextureFormat(device, window);
    texture_info.usage = SDL_GPU_TEXTUREUSAGE_COLOR_TARGET;
    texture_info.width = Size;
    texture_info.height = Size;
    texture_info.layer_count_or_depth = 1;
    texture_info.num_levels = 1;
    texture_info.sample_count = SDL_GPU_SAMPLECOUNT_1;
    auto* target = SDL_CreateGPUTexture(device, &texture_info);
    Require(target, "Create host color target");
    const SDL_GPUTransferBufferCreateInfo transfer_info{SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD, 4 * PitchPixels * Size, 0};
    auto* transfer = SDL_CreateGPUTransferBuffer(device, &transfer_info);
    Require(transfer, "Create readback buffer");

    for (bool layers : {false, true}) {
        auto* renderer = layers ? sharp_sdlgpu_create_with_layers(device, window, 1) : sharp_sdlgpu_create_with_clip_masks(device, window);
        Require(renderer, "Create SDL GPU stencil renderer");
        TestFrame(device, target, transfer, renderer, true);
        TestFrame(device, target, transfer, renderer, false, true);
        TestFrame(device, target, transfer, renderer, false);
        TestRmlGradients(device, target, transfer, renderer, true, layers);
        TestCreationShader(device, target, transfer, renderer, true, layers);
        if (layers) TestTextureCaptureRecovery(device, target, transfer, renderer);
        sharp_sdlgpu_destroy(renderer);
    }
    auto* plain = sharp_sdlgpu_create(device, window);
    Require(plain, "Create SDL GPU plain gradient renderer");
    TestRmlGradients(device, target, transfer, plain, false, false);
    TestCreationShader(device, target, transfer, plain, false, false);
    TestGradientArguments(device, target, transfer, plain);
    sharp_sdlgpu_destroy(plain);

    auto* layers_only = sharp_sdlgpu_create_with_layers(device, window, 0);
    Require(layers_only, "Create SDL GPU layer renderer without stencil");
    TestSiblingLayers(device, target, transfer, layers_only);
    TestSequentialMasks(device, target, transfer, layers_only);
    TestCanceledMask(device, target, layers_only);
    TestColorTransforms(device, target, transfer, texture_info.format, layers_only);
    TestSpatialFilters(device, target, transfer, layers_only);
    TestSpatialBounds(device, target, transfer, layers_only);
    sharp_sdlgpu_destroy(layers_only);

    SDL_ReleaseGPUTransferBuffer(device, transfer);
    SDL_ReleaseGPUTexture(device, target);
    std::printf("SDL GPU stencil, upload recovery, sibling layers, mask recycling, color transforms, spatial filters, gradients and Creation passed on %s.\n", SDL_GetGPUDeviceDriver(device));
    SDL_ReleaseWindowFromGPUDevice(device, window);
    SDL_DestroyGPUDevice(device);
    SDL_DestroyWindow(window);
    SDL_Quit();
}
