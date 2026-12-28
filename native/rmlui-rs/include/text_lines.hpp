#pragma once

#include <RmlUi/Core/ElementText.h>
#include <cmath>
#include <cstdint>
#include <limits>
#include <stdexcept>

namespace sharp {

inline Rml::ElementText& require_text_node(Rml::Element& element) {
    if (auto* text = dynamic_cast<Rml::ElementText*>(&element)) return *text;
    throw std::invalid_argument("The element is not a text node.");
}

enum TextLineFlags : uint8_t { TrimPrefix = 1, DecodeEscapes = 2, AllowEmpty = 4 };

inline bool generate_text_line(Rml::ElementText& node, int32_t offset, float maximum_width, float right_spacing,
                               uint8_t flags, size_t destination, size_t visitor) {
    if (!destination || !visitor)
        throw std::invalid_argument("Text line generation requires a destination and visitor.");
    if (!(maximum_width >= 0.f) || !std::isfinite(right_spacing))
        throw std::invalid_argument("Text line widths are invalid.");

    // ElementText::GenerateLine advances char pointers over UTF-8 bytes and reports a signed byte count.
    const auto& text = node.GetText();
    if (text.size() > size_t((std::numeric_limits<int32_t>::max)()) || offset < 0 || size_t(offset) > text.size())
        throw std::out_of_range("The UTF-8 text offset is outside the text.");
    if (size_t(offset) != text.size() && (static_cast<unsigned char>(text[size_t(offset)]) & 0xC0) == 0x80)
        throw std::invalid_argument("The UTF-8 text offset splits a Unicode scalar.");

    Rml::String line;
    int consumed = 0;
    float width = 0.f;
    const bool reached_end = node.GenerateLine(line, consumed, width, offset, maximum_width, right_spacing,
        (flags & TrimPrefix) != 0, (flags & DecodeEscapes) != 0, (flags & AllowEmpty) != 0);
    using Visit = int (*)(uintptr_t, const char*, size_t, int32_t, float);
    if (!reinterpret_cast<Visit>(visitor)(destination, line.data(), line.size(), consumed, width))
        throw std::runtime_error("Could not return the generated text line.");
    return reached_end;
}

inline void visit_text_lines(const Rml::ElementText& node, size_t destination, size_t visitor) {
    if (!destination || !visitor)
        throw std::invalid_argument("The text lines snapshot requires a destination and visitor.");
    using Visit = int (*)(uintptr_t, const char*, size_t, float, float, int32_t);
    const auto visit = reinterpret_cast<Visit>(visitor);
    for (const auto& line : node.GetLines()) {
        if (!visit(destination, line.text.data(), line.text.size(), line.position.x, line.position.y, line.width))
            throw std::runtime_error("Could not return the text line.");
    }
}

} // namespace sharp
