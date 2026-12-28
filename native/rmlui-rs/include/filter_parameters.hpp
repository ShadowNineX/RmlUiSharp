#pragma once

#include <RmlUi/Core/Dictionary.h>
#include <RmlUi/Core/StringUtilities.h>
#include <cmath>
#include <cstdlib>
#include <limits>

namespace sharp {
struct FilterParameters {
    float value, sigma;
    Rml::Colourb color;
    Rml::Vector2f offset;
};

inline bool narrow_filter_number(double value, float& output) {
    if (!std::isfinite(value) || std::abs(value) > (std::numeric_limits<float>::max)()) return false;
    output = float(value);
    return true;
}

inline bool read_render_number(const Rml::String& text, float& output) {
    const auto* start = text.c_str();
    char* end = nullptr;
    const double value = std::strtod(start, &end);
    return end != start && narrow_filter_number(value, output);
}

inline bool read_render_number(const Rml::Variant* value, float& output) {
    if (!value) return true;
    if (value->GetType() == Rml::Variant::STRING) return read_render_number(value->GetReference<Rml::String>(), output);
    double number;
    return value->GetInto(number) && narrow_filter_number(number, output);
}

inline bool read_render_vector2(const Rml::Variant* value, Rml::Vector2f& output) {
    if (!value) return true;
    Rml::Vector2f offset;
    if (value->GetType() == Rml::Variant::STRING) {
        Rml::StringList components;
        Rml::StringUtilities::ExpandString(components, value->GetReference<Rml::String>());
        if (components.size() < 2 || !read_render_number(components[0], offset.x) || !read_render_number(components[1], offset.y)) return false;
    } else if (value->GetType() == Rml::Variant::VECTOR2) {
        offset = value->GetReference<Rml::Vector2f>();
        if (!std::isfinite(offset.x) || !std::isfinite(offset.y)) return false;
    } else return false;
    output = offset;
    return true;
}

inline bool read_filter_color(const Rml::Variant* value, Rml::Colourb& output) {
    if (!value) return true;
    if (value->GetType() != Rml::Variant::COLOURB) return false;
    output = value->GetReference<Rml::Colourb>();
    return true;
}

inline FilterParameters project_filter_parameters(const Rml::String& name, const Rml::Dictionary& values) {
    FilterParameters result{1.f, name == "blur" ? 1.f : 0.f, Rml::Colourb(), Rml::Vector2f(0.f)};
    read_render_number(Rml::GetIf(values, "value"), result.value);
    read_render_number(Rml::GetIf(values, "sigma"), result.sigma);
    read_filter_color(Rml::GetIf(values, "color"), result.color);
    read_render_vector2(Rml::GetIf(values, "offset"), result.offset);
    return result;
}

inline bool valid_filter_sigma(float sigma) {
    // Pinned GL3 and D3D11 convert this exact float expression to int before clamping pass counts.
    return std::isfinite(sigma) && sigma >= 0.f && double(sigma * (2.f / 3.f)) <= (std::numeric_limits<int>::max)();
}

inline bool valid_named_builtin_filter(const Rml::String& name, const Rml::Dictionary& values) {
    if (name == "blur" || name == "drop-shadow") {
        float sigma = name == "blur" ? 1.f : 0.f;
        if (!read_render_number(Rml::GetIf(values, "sigma"), sigma) || !valid_filter_sigma(sigma)) return false;
        if (name == "blur") return true;
        Rml::Colourb color;
        Rml::Vector2f offset;
        return read_filter_color(Rml::GetIf(values, "color"), color) && read_render_vector2(Rml::GetIf(values, "offset"), offset);
    }
    if (name == "opacity" || name == "brightness" || name == "contrast" || name == "invert" || name == "grayscale" ||
        name == "sepia" || name == "hue-rotate" || name == "saturate") {
        float value;
        return read_render_number(Rml::GetIf(values, "value"), value);
    }
    return true;
}
} // namespace sharp
