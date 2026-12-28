#pragma once

#include <RmlUi/Core/Types.h>
#include <algorithm>
#include <array>
#include <cmath>
#include <optional>

// RmlUi 6.3 GL3 applies these RGB matrices to premultiplied samples.
// The fourth component is the straight-color bias multiplied by source alpha.
struct SdlGpuColorTransform {
    using Row = std::array<float, 4>;
    Row red;
    Row green;
    Row blue;
};

inline std::optional<SdlGpuColorTransform> MakeColorTransform(const Rml::String& name, float value) {
    auto scale_bias = [](float scale, float bias) -> SdlGpuColorTransform {
        return {{scale, 0, 0, bias}, {0, scale, 0, bias}, {0, 0, scale, bias}};
    };
    auto mix_identity = [](float amount, SdlGpuColorTransform transform) {
        for (auto* row : {&transform.red, &transform.green, &transform.blue})
            for (float& coefficient : *row) coefficient *= amount;
        transform.red[0] += 1.f - amount;
        transform.green[1] += 1.f - amount;
        transform.blue[2] += 1.f - amount;
        return transform;
    };

    if (name == "brightness") return scale_bias(value, 0.f);
    if (name == "contrast") return scale_bias(value, 0.5f - 0.5f * value);
    if (name == "invert") {
        const float amount = std::clamp(value, 0.f, 1.f);
        return scale_bias(1.f - 2.f * amount, amount);
    }
    if (name == "grayscale") {
        constexpr SdlGpuColorTransform::Row gray{.2126f, .7152f, .0722f, 0.f};
        return mix_identity(value, {gray, gray, gray});
    }
    if (name == "sepia")
        return mix_identity(value, {{.393f, .769f, .189f, 0.f}, {.349f, .686f, .168f, 0.f}, {.272f, .534f, .131f, 0.f}});
    if (name == "saturate") {
        // Keep the saturation multiplier on the diagonal instead of precomputing 1 - amount.
        const float strength = 1.f - value;
        const SdlGpuColorTransform::Row gray{.213f * strength, .715f * strength, .072f * strength, 0.f};
        auto matrix = SdlGpuColorTransform{gray, gray, gray};
        matrix.red[0] += value;
        matrix.green[1] += value;
        matrix.blue[2] += value;
        return matrix;
    }
    if (name == "hue-rotate") {
        const float s = std::sin(value);
        const float c = std::cos(value);
        return SdlGpuColorTransform{
            {.213f + .787f*c - .213f*s, .715f - .715f*c - .715f*s, .072f - .072f*c + .928f*s, 0.f},
            {.213f - .213f*c + .143f*s, .715f + .285f*c + .140f*s, .072f - .072f*c - .283f*s, 0.f},
            {.213f - .213f*c - .787f*s, .715f - .715f*c + .715f*s, .072f + .928f*c + .072f*s, 0.f}
        };
    }
    return {};
}

static_assert(sizeof(SdlGpuColorTransform) == 12 * sizeof(float), "The color transform shader requires three packed float4 rows.");
