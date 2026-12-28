#pragma once

#include "../include/filter_parameters.hpp"
#include <RmlUi/Core/DecorationTypes.h>
#include <RmlUi/Core/SystemInterface.h>
#include <algorithm>
#include <memory>

void RenderInterface_SDL_GPU::CreateDecoratorPipelines(SDL_GPUGraphicsPipelineCreateInfo info, SDL_GPUShader* shader,
    SDL_GPUGraphicsPipeline*& normal, SDL_GPUGraphicsPipeline*& masked) {
    info.fragment_shader = shader;
    normal = SDL_CreateGPUGraphicsPipeline(device, &info);
    if (stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID) {
        auto& stencil = info.depth_stencil_state;
        stencil.enable_stencil_test = true;
        stencil.compare_mask = 0xff;
        stencil.front_stencil_state = {SDL_GPU_STENCILOP_KEEP, SDL_GPU_STENCILOP_KEEP, SDL_GPU_STENCILOP_KEEP, SDL_GPU_COMPAREOP_EQUAL};
        stencil.back_stencil_state = stencil.front_stencil_state;
        masked = SDL_CreateGPUGraphicsPipeline(device, &info);
    }
}

CompiledShaderHandle RenderInterface_SDL_GPU::CompileShader(const String& name, const Dictionary& parameters) {
    if (name == "shader") {
        if (Rml::Get(parameters, "value", Rml::String()) != "creation") return 0;
        Vector2f dimensions(0.f);
        if (!sharp::read_render_vector2(Rml::GetIf(parameters, "dimensions"), dimensions) ||
            dimensions.x <= 0.f || dimensions.y <= 0.f) return 0;
        SdlGpuCreation creation;
        if (!sharp::narrow_filter_number(double(dimensions.x) / dimensions.y, creation.aspect_ratio) ||
            creation.aspect_ratio <= 0.f) return 0;
        return RegisterDecoratorShader(creation);
    }

    enum class Kind { Linear, Radial, Conic, Constant };
    Kind kind;
    Vector2f origin(0.f), axis(0.f);
    if (name == "linear-gradient") {
        kind = Kind::Linear;
        Vector2f end(0.f);
        if (!sharp::read_render_vector2(Rml::GetIf(parameters, "p0"), origin) ||
            !sharp::read_render_vector2(Rml::GetIf(parameters, "p1"), end)) return 0;
        const double x = double(end.x) - origin.x;
        const double y = double(end.y) - origin.y;
        const double length_squared = x * x + y * y;
        if (length_squared == 0.0 ||
            !sharp::narrow_filter_number(x / length_squared, axis.x) ||
            !sharp::narrow_filter_number(y / length_squared, axis.y)) kind = Kind::Constant;
    }
    else if (name == "radial-gradient") {
        kind = Kind::Radial;
        Vector2f radius(1.f);
        if (!sharp::read_render_vector2(Rml::GetIf(parameters, "center"), origin) ||
            !sharp::read_render_vector2(Rml::GetIf(parameters, "radius"), radius) ||
            radius.x < 0.f || radius.y < 0.f) return 0;
        if (radius.x == 0.f || radius.y == 0.f ||
            !sharp::narrow_filter_number(1.0 / radius.x, axis.x) ||
            !sharp::narrow_filter_number(1.0 / radius.y, axis.y)) kind = Kind::Constant;
    }
    else if (name == "conic-gradient") {
        kind = Kind::Conic;
        float angle = 0.f;
        if (!sharp::read_render_vector2(Rml::GetIf(parameters, "center"), origin) ||
            !sharp::read_render_number(Rml::GetIf(parameters, "angle"), angle)) return 0;
        axis = {std::cos(angle), std::sin(angle)};
    }
    else return 0;

    const auto* item = Rml::GetIf(parameters, "color_stop_list");
    if (!item || item->GetType() != Variant::COLORSTOPLIST) return 0;
    const auto& stops = item->GetReference<Rml::ColorStopList>();
    const size_t count = std::min(stops.size(), size_t(SdlGpuGradient::MaxStops));
    if (count == 0) return 0;
    const bool repeating = Rml::Get(parameters, "repeating", false);

    SdlGpuGradient gradient;
    gradient.control = {static_cast<float>(kind), static_cast<float>(count), repeating ? 1.f : 0.f, 0.f};
    gradient.axis = {origin.x, origin.y, axis.x, axis.y};
    auto normalize = [](byte channel) { return static_cast<float>(channel) / 255.f; };
    for (size_t i = 0; i < count; ++i) {
        const auto& stop = stops[i];
        if (stop.position.unit != Rml::Unit::NUMBER || !std::isfinite(stop.position.number) ||
            (i > 0 && stop.position.number < stops[i - 1].position.number)) return 0;
        gradient.positions[i / 4][i % 4] = stop.position.number;
        gradient.colors[i] = {normalize(stop.color.red), normalize(stop.color.green), normalize(stop.color.blue), normalize(stop.color.alpha)};
    }
    // Position differences must stay representable during interpolation and repeating phase.
    float span;
    if (!sharp::narrow_filter_number(double(stops[count - 1].position.number) - stops.front().position.number, span)) return 0;
    return RegisterDecoratorShader(gradient);
}

CompiledShaderHandle RenderInterface_SDL_GPU::RegisterDecoratorShader(SdlGpuDecoratorShader shader) {
    auto compiled = std::make_shared<const SdlGpuDecoratorShader>(std::move(shader));
    const auto handle = reinterpret_cast<CompiledShaderHandle>(compiled.get());
    decorator_shaders.emplace(handle, std::move(compiled));
    return handle;
}

void RenderInterface_SDL_GPU::RenderShader(CompiledShaderHandle shader, CompiledGeometryHandle geometry, Vector2f translation, TextureHandle) {
    const auto iterator = decorator_shaders.find(shader);
    if (iterator == decorator_shaders.end() || geometry == 0) return;
    float phase = 0.f;
    if (std::holds_alternative<SdlGpuCreation>(*iterator->second)) {
        // Sample the system clock when RmlUi requests the draw, even when playback happens later.
        auto* system = Rml::GetSystemInterface();
        const double elapsed = system ? system->GetElapsedTime() : 0.0;
        if (std::isfinite(elapsed)) phase = static_cast<float>(std::remainder(elapsed, 2.0 * 3.14159265358979323846));
    }
    commands.push_back(Rml::MakeUnique<DecoratorShaderCommand>(iterator->second, geometry, translation, phase));
}

void RenderInterface_SDL_GPU::ReleaseShader(CompiledShaderHandle shader) {
    decorator_shaders.erase(shader);
}

void RenderInterface_SDL_GPU::DrawDecoratorShader(const SdlGpuDecoratorShader& shader, CompiledGeometryHandle geometry,
    Vector2f translation, float phase) {
    if (layer_error || stencil_pass_error || geometry_upload_error || (clip_enabled && (clip_reference == 0 || clip_reference > 255)))
        return;
    if (!BeginRenderPass()) return;
    SDL_GPUGraphicsPipeline* pipeline;
    if (const auto* gradient = std::get_if<SdlGpuGradient>(&shader)) {
        SDL_PushGPUFragmentUniformData(command_buffer, 0, gradient, sizeof(*gradient));
        pipeline = clip_enabled ? masked_gradient_pipeline : gradient_pipeline;
    }
    else {
        const std::array<float, 4> uniform{phase, std::get<SdlGpuCreation>(shader).aspect_ratio, 0.f, 0.f};
        SDL_PushGPUFragmentUniformData(command_buffer, 0, &uniform, sizeof(uniform));
        pipeline = clip_enabled ? masked_creation_pipeline : creation_pipeline;
    }
    DrawGeometry(geometry, translation, 0, pipeline, static_cast<uint8_t>(clip_reference));
}
