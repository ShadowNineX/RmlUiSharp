#pragma once

#include "filter_parameters.hpp"
#include <RmlUi/Core/DecorationTypes.h>
#include <algorithm>
#include <cmath>
#include <vector>

namespace sharp {
struct ColorStop {
    float position;
    Rml::ColourbPremultiplied color;
};

struct ShaderParameters {
    int repeating;
    Rml::Vector2f p0, p1, center, radius;
    float angle;
    const char* value;
    Rml::Vector2f dimensions;
    const ColorStop* stops;
    size_t stop_count;
};

// Storage for the existing projected callback. The raw dictionary is borrowed separately.
class ShaderProjection {
    ShaderParameters projected{0, Rml::Vector2f(0.f), Rml::Vector2f(0.f), Rml::Vector2f(0.f), Rml::Vector2f(1.f),
        0.f, nullptr, Rml::Vector2f(0.f), nullptr, 0};
    Rml::String value;
    std::vector<ColorStop> stops;

    static bool valid_linear_axis(Rml::Vector2f start, Rml::Vector2f end) {
        const double x = double(end.x) - start.x, y = double(end.y) - start.y;
        return x * x + y * y <= std::numeric_limits<float>::max();
    }

    static bool valid_inverse_radius(float radius) {
        return radius > 0 && 1. / radius <= std::numeric_limits<float>::max();
    }

    static bool valid_creation_size(Rml::Vector2f size) {
        return size.x > 0 && size.y > 0 && double(size.x) / size.y <= std::numeric_limits<float>::max();
    }

    bool read_stops(const Rml::Variant* item, bool gradient) {
        if (!item || item->GetType() != Rml::Variant::COLORSTOPLIST) return !gradient;
        const auto& list = item->GetReference<Rml::ColorStopList>();
        if (list.size() > size_t(std::numeric_limits<int>::max())) return false;
        stops.reserve(list.size());
        for (const auto& stop : list) {
            if (!std::isfinite(stop.position.number) || (gradient && stop.position.unit != Rml::Unit::NUMBER)) {
                if (gradient) return false;
                stops.clear();
                return true;
            }
            stops.push_back({stop.position.number, stop.color});
        }
        return !gradient || (!stops.empty() && (!projected.repeating ||
            std::abs(double(stops.back().position) - stops.front().position) <= std::numeric_limits<float>::max()));
    }

public:
    bool read(const Rml::String& name, const Rml::Dictionary& values) {
        value = Rml::Get(values, "value", Rml::String());
        projected.repeating = int(Rml::Get(values, "repeating", false));
        const bool start = read_render_vector2(Rml::GetIf(values, "p0"), projected.p0);
        const bool end = read_render_vector2(Rml::GetIf(values, "p1"), projected.p1);
        const bool center = read_render_vector2(Rml::GetIf(values, "center"), projected.center);
        const bool radius = read_render_vector2(Rml::GetIf(values, "radius"), projected.radius);
        const bool angle = read_render_number(Rml::GetIf(values, "angle"), projected.angle);
        const bool dimensions = read_render_vector2(Rml::GetIf(values, "dimensions"), projected.dimensions);
        const bool linear = name == "linear-gradient", radial = name == "radial-gradient", conic = name == "conic-gradient";
        if (linear && (!start || !end || !valid_linear_axis(projected.p0, projected.p1))) return false;
        if (radial && (!center || !radius || !valid_inverse_radius(projected.radius.x) || !valid_inverse_radius(projected.radius.y))) return false;
        if (conic && (!center || !angle)) return false;
        if (name == "shader" && value == "creation" && (!dimensions || !valid_creation_size(projected.dimensions))) return false;
        return read_stops(Rml::GetIf(values, "color_stop_list"), linear || radial || conic);
    }

    bool read_direct(const Rml::String& name, const Rml::Dictionary& values) {
        if (!read(name, values)) return false;
        const bool linear = name == "linear-gradient";
        if (!linear && name != "radial-gradient" && name != "conic-gradient") return true;

        if (linear) {
            // Both the axis and its squared length are rounded as floats on GL3 and D3D11.
            const auto axis = projected.p1 - projected.p0;
            const float length_squared = axis.x * axis.x + axis.y * axis.y;
            if (!std::isnormal(length_squared)) return false;
        }
        for (size_t i = 1; i < stops.size(); ++i)
            if (stops[i].position < stops[i - 1].position) return false;
        if (!projected.repeating) return true;

        // Pinned GPU backends upload at most 16 stops. A later stop cannot rescue a
        // zero-length period in the prefix actually used by the fragment shader.
        constexpr size_t gpu_stop_limit = 16;
        const float period = stops[std::min(stops.size(), gpu_stop_limit) - 1].position - stops.front().position;
        return period > 0.f && std::isnormal(period);
    }

    ShaderParameters parameters() const {
        auto result = projected;
        result.value = value.c_str();
        result.stops = stops.data();
        result.stop_count = stops.size();
        return result;
    }
};
} // namespace sharp
