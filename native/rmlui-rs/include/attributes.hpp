#pragma once

#include "host.hpp"
#include "variant_parsing.hpp"
#include <stdexcept>

namespace sharp {

// Keep conversions in RmlUi. GetAttribute<T> applies exactly the same type
// converters and default value handling as a native caller.
template<class T>
inline Rml::Variant read_as(const Rml::Element& element, const Rml::String& name, const Rml::Variant& fallback) {
    return Rml::Variant(element.GetAttribute<T>(name, fallback.GetReference<T>()));
}

template<class T, class Number>
inline bool attribute_number_fits(Number value) {
    using Limits = std::numeric_limits<T>;
    if constexpr (std::is_floating_point_v<T>) {
        const double number = double(value);
        return std::isfinite(number) && std::abs(number) <= double((Limits::max)());
    } else if constexpr (std::is_floating_point_v<Number>) {
        const double number = double(value);
        if (!std::isfinite(number)) return false;
        // RmlUi truncates floating-point values on integer reads. Compare the truncated value
        // against exact power-of-two bounds, including for 64-bit destinations.
        const double truncated = std::trunc(number);
        const double upper = std::ldexp(1.0, Limits::digits);
        const double lower = std::is_signed_v<T> ? -upper : 0;
        return truncated >= lower && truncated < upper;
    } else if constexpr (std::is_signed_v<T> && std::is_signed_v<Number>) {
        return int64_t(value) >= int64_t((Limits::min)()) && int64_t(value) <= int64_t((Limits::max)());
    } else {
        if constexpr (std::is_signed_v<Number>) {
            if (value < 0) return false;
        }
        return uint64_t(value) <= uint64_t((Limits::max)());
    }
}

template<class T>
inline bool attribute_number_fits(const Rml::Variant& value) {
    using V = Rml::Variant;
    switch (value.GetType()) {
    case V::INT: return attribute_number_fits<T>(value.GetReference<int>());
    case V::UINT: return attribute_number_fits<T>(value.GetReference<unsigned>());
    case V::INT64: return attribute_number_fits<T>(value.GetReference<int64_t>());
    case V::UINT64: return attribute_number_fits<T>(value.GetReference<uint64_t>());
    case V::FLOAT: return attribute_number_fits<T>(value.GetReference<float>());
    case V::DOUBLE: return attribute_number_fits<T>(value.GetReference<double>());
    default: return true;
    }
}

template<class T, size_t Components = 1>
inline Rml::Variant read_checked_attribute(const Rml::Element& element, const Rml::String& name, const Rml::Variant& fallback) {
    using V = Rml::Variant;
    const auto* input = element.GetAttribute(name);
    if (!input) return fallback;
    if (input->GetType() == V::STRING) {
        V converted;
        if (!parse_variant_text<T, Components>(input->GetReference<Rml::String>(), converted)) return fallback;
        return converted;
    }
    if constexpr (Components == 1) {
        if (!attribute_number_fits<T>(*input)) return fallback;
    } else if (input->GetType() == fallback.GetType()) {
        const auto& value = input->GetReference<T>();
        for (size_t i = 0; i < Components; ++i)
            if (!std::isfinite(value[i])) return fallback;
    }
    if (fallback.GetType() == V::NONE) {
        T value{};
        return input->GetInto(value) ? V(value) : fallback;
    }
    return V(input->Get(fallback.GetReference<T>()));
}

inline Rml::Variant read_attribute(const Rml::Element& element, const Rml::String& name, const Rml::Variant& fallback) {
    using V = Rml::Variant;
    switch (fallback.GetType()) {
    // Enum reads use a signed intermediate and need to distinguish any valid Int64 from failure.
    case V::NONE: return read_checked_attribute<int64_t>(element, name, fallback);
    case V::BOOL: return read_as<bool>(element, name, fallback);
    case V::BYTE: return read_checked_attribute<Rml::byte>(element, name, fallback);
    case V::CHAR: return read_as<char>(element, name, fallback);
    case V::INT: return read_checked_attribute<int>(element, name, fallback);
    case V::UINT: return read_checked_attribute<unsigned>(element, name, fallback);
    case V::INT64: return read_checked_attribute<int64_t>(element, name, fallback);
    case V::UINT64: return read_checked_attribute<uint64_t>(element, name, fallback);
    case V::FLOAT: return read_checked_attribute<float>(element, name, fallback);
    case V::DOUBLE: return read_checked_attribute<double>(element, name, fallback);
    case V::STRING: return read_as<Rml::String>(element, name, fallback);
    case V::VECTOR2: return read_checked_attribute<Rml::Vector2f, 2>(element, name, fallback);
    case V::VECTOR3: return read_checked_attribute<Rml::Vector3f, 3>(element, name, fallback);
    case V::VECTOR4: return read_checked_attribute<Rml::Vector4f, 4>(element, name, fallback);
    case V::COLOURB: {
        const auto* input = element.GetAttribute(name);
        Rml::Colourb converted{};
        // The native color parser can change the destination before rejecting the text.
        if (!input || !input->GetInto(converted)) return fallback;
        return V(converted);
    }
    case V::COLOURF: return read_checked_attribute<Rml::Colourf, 4>(element, name, fallback);
    case V::COLORSTOPLIST: return read_as<Rml::ColorStopList>(element, name, fallback);
    case V::BOXSHADOWLIST: return read_as<Rml::BoxShadowList>(element, name, fallback);
    default: throw std::runtime_error("Unsupported attribute type.");
    }
}

} // namespace sharp
