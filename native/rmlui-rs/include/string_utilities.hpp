#pragma once

#include "rust/cxx.h"
#include <RmlUi/Core/StringUtilities.h>
#include <charconv>
#include <cstdint>
#include <stdexcept>
#include <string_view>
#include <utility>

namespace sharp {

inline void validate_rml_character_entities(std::string_view text) {
    // RmlUi can log or emit invalid UTF-8 for numeric entities outside the Unicode scalar range.
    for (size_t entity = text.find("&#"); entity != text.npos; entity = text.find("&#", entity + 2)) {
        size_t first = entity + 2;
        const bool hexadecimal = first < text.size() && text[first] == 'x';
        first += hexadecimal;
        size_t end = first;
        for (; end < text.size() && end - first < 8; ++end) {
            const char ch = text[end];
            if (!(ch >= '0' && ch <= '9') && !(hexadecimal && ((ch >= 'a' && ch <= 'f') || (ch >= 'A' && ch <= 'F'))))
                break;
        }
        if (end == first || end == text.size() || text[end] != ';')
            continue;

        uint32_t scalar = 0;
        std::from_chars(text.data() + first, text.data() + end, scalar, hexadecimal ? 16 : 10);
        if (scalar > 0x10ffff || (scalar >= 0xd800 && scalar <= 0xdfff))
            throw std::invalid_argument("The RML numeric entity is outside the Unicode scalar range.");
    }
}

inline rust::String rml_transform_entities(rust::Str utf8, bool decode) {
    const Rml::String text(utf8.data(), utf8.size());
    if (decode)
        validate_rml_character_entities(text);
    auto result = decode ? Rml::StringUtilities::DecodeRml(text) : Rml::StringUtilities::EncodeRml(text);
    return rust::String(result.data(), result.size());
}

inline rust::Vec<rust::String> rml_expand_string(rust::Str utf8, uint8_t delimiter, uint8_t quote,
                                               uint8_t unquote, bool ignore_repeated_delimiters) {
    const Rml::String text(utf8.data(), utf8.size());
    Rml::StringList values;
    if (quote == 0)
        Rml::StringUtilities::ExpandString(values, text, char(delimiter), ignore_repeated_delimiters);
    else
        Rml::StringUtilities::ExpandString(values, text, char(delimiter), char(quote), char(unquote), ignore_repeated_delimiters);

    rust::Vec<rust::String> result;
    result.reserve(values.size());
    for (const auto& value : values)
        result.emplace_back(value.data(), value.size());
    return result;
}

inline int32_t rml_convert_utf8_offset(rust::Str text, int32_t offset, bool scalar_to_byte) {
    const Rml::StringView view(text.data(), text.data() + text.size());
    return scalar_to_byte ?
        Rml::StringUtilities::ConvertCharacterOffsetToByteOffset(view, offset) :
        Rml::StringUtilities::ConvertByteOffsetToCharacterOffset(view, offset);
}

enum class StringTransform : uint8_t { LowerAscii, UpperAscii, TrimTrailingDotZeros };

inline rust::String rml_transform_string(rust::Str utf8, uint8_t operation) {
    Rml::String text(utf8.data(), utf8.size());
    switch (StringTransform(operation)) {
    case StringTransform::LowerAscii: text = Rml::StringUtilities::ToLower(std::move(text)); break;
    case StringTransform::UpperAscii: text = Rml::StringUtilities::ToUpper(std::move(text)); break;
    case StringTransform::TrimTrailingDotZeros: Rml::StringUtilities::TrimTrailingDotZeros(text); break;
    default: throw std::invalid_argument("Unknown string transformation.");
    }
    return rust::String(text.data(), text.size());
}

inline bool rml_compare_ascii_ignore_case(rust::Str left, rust::Str right) {
    const Rml::StringView lhs(left.data(), left.data() + left.size());
    const Rml::StringView rhs(right.data(), right.data() + right.size());
    return Rml::StringUtilities::StringCompareCaseInsensitive(lhs, rhs);
}

inline int32_t rml_seek_utf8_boundary(rust::Str text, int32_t offset, bool forward) {
    // Rust supplies a sized string, so the byte at its end must never be dereferenced.
    if (size_t(offset) == text.size())
        return offset;
    const char* const position = text.data() + offset;
    const char* const boundary = forward ?
        Rml::StringUtilities::SeekForwardUTF8(position, text.data() + text.size()) :
        Rml::StringUtilities::SeekBackwardUTF8(position, text.data());
    return int32_t(boundary - text.data());
}

} // namespace sharp
