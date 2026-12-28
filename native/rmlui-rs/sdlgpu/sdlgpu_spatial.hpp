#pragma once

#include <RmlUi/Core/Types.h>
#include <array>
#include <optional>

struct SdlGpuShadow {
    Rml::Vector2f offset;
    std::array<float, 4> color;
};

struct SdlGpuSpatialFilter {
    float sigma = 0.f;
    std::optional<SdlGpuShadow> shadow;
};

enum class SdlGpuSpatialOperation { Blur, Downscale, Upscale, Shadow };

struct SdlGpuSpatialUniform {
    std::array<float, 4> bounds{};
    std::array<float, 4> destination{};
    std::array<float, 4> control{};
    std::array<float, 4> weights{};
    std::array<float, 4> shadow_color{};
};

static_assert(sizeof(SdlGpuSpatialUniform) == 20 * sizeof(float), "The spatial shader requires five packed float4 rows.");
