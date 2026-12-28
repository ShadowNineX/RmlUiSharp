#pragma once

#include <RmlUi/Core/Box.h>
#include <RmlUi/Core/RenderBox.h>
#include <algorithm>
#include <array>
#include <cmath>
#include <stdexcept>

namespace sharp {
inline Rml::Vector2f layout_dimensions(float width, float height) {
    if (!std::isfinite(width) || !std::isfinite(height) || width < 0 || height < 0)
        throw std::invalid_argument("Layout dimensions must be finite and nonnegative.");
    return {width, height};
}

inline Rml::BoxArea box_area(int area) {
    if (area < int(Rml::BoxArea::Margin) || area > int(Rml::BoxArea::Content))
        throw std::invalid_argument("Invalid box area.");
    return Rml::BoxArea(area);
}

// RmlBox stores content followed by margin, border and padding in clockwise order.
// Use public Box methods so the binding never depends on the native class layout.
using BoxData = std::array<float, 14>;
inline BoxData box_data(const Rml::Box& box) {
    const auto size = box.GetSize();
    BoxData data{size.x, size.y};
    for (int area = 0; area < Rml::Box::num_areas; ++area)
        for (int edge = 0; edge < Rml::Box::num_edges; ++edge)
            data[2 + 4 * area + edge] = box.GetEdge(Rml::BoxArea(area), Rml::BoxEdge(edge));
    return data;
}

inline Rml::Box make_box(const BoxData& data) {
    if (!std::all_of(data.begin(), data.end(), [](float v) { return std::isfinite(v); }))
        throw std::invalid_argument("Box components must be finite.");
    Rml::Box box(Rml::Vector2f(data[0], data[1]));
    for (int area = 0; area < Rml::Box::num_areas; ++area)
        for (int edge = 0; edge < Rml::Box::num_edges; ++edge)
            box.SetEdge(Rml::BoxArea(area), Rml::BoxEdge(edge), data[2 + 4 * area + edge]);
    return box;
}

inline std::array<float, 12> render_box_data(const Rml::RenderBox& box) {
    const auto size = box.GetFillSize();
    const auto offset = box.GetBorderOffset();
    const auto widths = box.GetBorderWidths();
    const auto radii = box.GetBorderRadius();
    return {size.x, size.y, offset.x, offset.y, widths[0], widths[1], widths[2], widths[3],
            radii[0], radii[1], radii[2], radii[3]};
}
} // namespace sharp
