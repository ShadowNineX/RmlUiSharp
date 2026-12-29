#pragma once

#include <RmlUi/Core/StringUtilities.h>
#include <RmlUi/Core/Variant.h>
#include <cctype>
#include <cerrno>
#include <cmath>
#include <cstdlib>
#include <limits>
#include <stdexcept>
#include <type_traits>

namespace sharp {

// RmlUi's %d, %u and %hhu conversions accept a decimal prefix. Use the same
// native locale and check the wide result before narrowing instead of risking
// an unrepresentable scanf assignment. Keep the 64-bit path entirely integral.
template<class T>
inline bool parse_variant_integer(const Rml::String& text, T& result) {
    const char* start = text.c_str();
    char* end = nullptr;
    const int saved_errno = errno;
    errno = 0;
    std::conditional_t<std::is_signed_v<T>, long long, unsigned long long> value;
    if constexpr (std::is_signed_v<T>) value = std::strtoll(start, &end, 10);
    else value = std::strtoull(start, &end, 10);
    const bool overflow = errno == ERANGE;
    errno = saved_errno;
    if (start == end || overflow || value > (std::numeric_limits<T>::max)()) return false;
    if constexpr (std::is_signed_v<T>) {
        if (value < (std::numeric_limits<T>::min)()) return false;
    } else {
        // strtoull negates modulo its width. Reject negative magnitudes even
        // when that would wrap to a small positive value. Negative zero fits.
        while (std::isspace(static_cast<unsigned char>(*start))) ++start;
        if (*start == '-' && value != 0) return false;
    }
    result = static_cast<T>(value);
    return true;
}

// Match the numeric prefix that RmlUi 6.3 reads with atof and retain the range
// information. The native conversion accepts junk as zero and ignores suffixes.
template<class T>
inline bool parse_variant_number(const Rml::String& text, T& result) {
    const int saved_errno = errno;
    errno = 0;
    const double value = std::strtod(text.c_str(), nullptr);
    const bool range_error = errno == ERANGE;
    errno = saved_errno;
    const double magnitude = std::abs(value);
    // Directed rounding can report overflow with a finite result. Finite underflow is representable.
    if (!std::isfinite(value) || magnitude > (std::numeric_limits<T>::max)() ||
        (range_error && magnitude > (std::numeric_limits<double>::min)()))
        return false;
    result = static_cast<T>(value);
    return true;
}

template<class T, size_t Components = 1>
inline bool parse_variant_text(const Rml::String& text, Rml::Variant& result) {
    T value{};
    if constexpr (Components > 1) {
        // Use the same quoting, whitespace and empty-field rules as TypeConverterStringVector.
        Rml::StringList fields;
        Rml::StringUtilities::ExpandString(fields, text);
        if (fields.size() < Components) return false;
        for (size_t i = 0; i < Components; ++i)
            if (!parse_variant_number(fields[i], value[i])) return false;
    } else if constexpr (std::is_same_v<T, bool> || std::is_same_v<T, Rml::Colourb>) {
        if (!Rml::TypeConverter<Rml::String, T>::Convert(text, value)) return false;
    } else if constexpr (std::is_integral_v<T>) {
        if (!parse_variant_integer(text, value)) return false;
    } else {
        if (!parse_variant_number(text, value)) return false;
    }
    result = value;
    return true;
}

inline bool parse_variant_text(const Rml::String& text, int kind, Rml::Variant& result) {
    using V = Rml::Variant;
    switch (kind) {
    case V::BOOL: return parse_variant_text<bool>(text, result);
    case V::BYTE: return parse_variant_text<Rml::byte>(text, result);
    case V::INT: return parse_variant_text<int>(text, result);
    case V::UINT: return parse_variant_text<unsigned>(text, result);
    case V::INT64: return parse_variant_text<int64_t>(text, result);
    case V::UINT64: return parse_variant_text<uint64_t>(text, result);
    case V::FLOAT: return parse_variant_text<float>(text, result);
    case V::DOUBLE: return parse_variant_text<double>(text, result);
    case V::VECTOR2: return parse_variant_text<Rml::Vector2f, 2>(text, result);
    case V::VECTOR3: return parse_variant_text<Rml::Vector3f, 3>(text, result);
    case V::VECTOR4: return parse_variant_text<Rml::Vector4f, 4>(text, result);
    case V::COLOURF: return parse_variant_text<Rml::Colourf, 4>(text, result);
    case V::COLOURB: return parse_variant_text<Rml::Colourb>(text, result);
    default: throw std::invalid_argument("Unsupported variant parsing destination.");
    }
}

} // namespace sharp
