#pragma once

#include "rust/cxx.h"
#include <RmlUi/Core/Mesh.h>
#include <RmlUi/Core/MeshUtilities.h>
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <limits>
#include <stdexcept>

namespace sharp {

inline Rml::ColourbPremultiplied mesh_color(uint32_t rgba) {
    return {uint8_t(rgba), uint8_t(rgba >> 8), uint8_t(rgba >> 16), uint8_t(rgba >> 24)};
}

inline Rml::RenderBox mesh_render_box(rust::Slice<const float> data) {
    // RmlUi converts radius / 6 to int before clamping its tessellation count.
    const double radius_limit = 6. * ((std::numeric_limits<int>::max)() - 3.);
    if (data[0] < 0.f || data[1] < 0.f ||
        std::any_of(data.begin() + 4, data.end(), [](float value) { return value < 0.f; }) ||
        std::any_of(data.begin() + 8, data.end(), [radius_limit](float value) { return value >= radius_limit; }))
        throw std::invalid_argument("Mesh box dimensions or radii are out of range.");

    // An empty fill axis collapses its corners. Avoid the upstream radius scaling
    // dividing zero by zero when a collapsed side also has two zero radii.
    const auto radii = data[0] == 0.f || data[1] == 0.f ? Rml::CornerSizes{} :
        Rml::CornerSizes{data[8], data[9], data[10], data[11]};
    return {{data[0], data[1]}, {data[2], data[3]}, {data[4], data[5], data[6], data[7]}, radii};
}

// Each operation writes a fresh native mesh, then lends its complete buffers for a synchronous copy.
inline void generate_mesh(uint8_t kind, rust::Slice<const float> data, rust::Slice<const uint32_t> colors,
                          size_t destination, size_t visitor) {
    enum Kind : uint8_t { Quad, TexturedQuad, Line, Background, BackgroundBorder };
    if (kind > BackgroundBorder || !destination || !visitor)
        throw std::invalid_argument("Mesh generation requires a valid operation, destination and visitor.");

    const size_t count = kind >= Background ? 12 : kind == TexturedQuad ? 8 : 4;
    if (data.size() != count || colors.size() != (kind == BackgroundBorder ? 5 : 1) ||
        !std::all_of(data.begin(), data.end(), [](float value) { return std::isfinite(value); }))
        throw std::invalid_argument("Invalid mesh data.");

    Rml::Mesh mesh;
    const auto color = mesh_color(colors[0]);
    switch (kind) {
    case Quad:
        Rml::MeshUtilities::GenerateQuad(mesh, {data[0], data[1]}, {data[2], data[3]}, color);
        break;
    case TexturedQuad:
        Rml::MeshUtilities::GenerateQuad(mesh, {data[0], data[1]}, {data[2], data[3]}, color,
            {data[4], data[5]}, {data[6], data[7]});
        break;
    case Line:
        Rml::MeshUtilities::GenerateLine(mesh, {data[0], data[1]}, {data[2], data[3]}, color);
        break;
    case Background:
        Rml::MeshUtilities::GenerateBackground(mesh, mesh_render_box(data), color);
        break;
    case BackgroundBorder: {
        const Rml::ColourbPremultiplied edges[] = {
            mesh_color(colors[1]), mesh_color(colors[2]), mesh_color(colors[3]), mesh_color(colors[4])
        };
        Rml::MeshUtilities::GenerateBackgroundBorder(mesh, mesh_render_box(data), color, edges);
        break;
    }
    }

    if (!std::all_of(mesh.vertices.begin(), mesh.vertices.end(), [](const Rml::Vertex& vertex) {
            return std::isfinite(vertex.position.x) && std::isfinite(vertex.position.y);
        }))
        throw std::invalid_argument("Generated mesh positions must be finite.");

    using Visit = int (*)(uintptr_t, const Rml::Vertex*, size_t, const int*, size_t);
    if (!reinterpret_cast<Visit>(visitor)(destination, mesh.vertices.data(), mesh.vertices.size(),
            mesh.indices.data(), mesh.indices.size()))
        throw std::runtime_error("Could not return the generated mesh.");
}

} // namespace sharp
