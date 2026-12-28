#pragma once

#include "host.hpp"
#include <stdexcept>

namespace sharp {

// Keep conversions in RmlUi. GetAttribute<T> applies exactly the same type
// converters and default value handling as a native caller.
template<class T>
inline Rml::Variant read_as(const Rml::Element& element, const Rml::String& name, const Rml::Variant& fallback) {
    return Rml::Variant(element.GetAttribute<T>(name, fallback.GetReference<T>()));
}

inline Rml::Variant read_attribute(const Rml::Element& element, const Rml::String& name, const Rml::Variant& fallback) {
    using V = Rml::Variant;
    switch (fallback.GetType()) {
    case V::BOOL: return read_as<bool>(element, name, fallback);
    case V::BYTE: return read_as<Rml::byte>(element, name, fallback);
    case V::CHAR: return read_as<char>(element, name, fallback);
    case V::INT: return read_as<int>(element, name, fallback);
    case V::UINT: return read_as<unsigned>(element, name, fallback);
    case V::INT64: return read_as<int64_t>(element, name, fallback);
    case V::UINT64: return read_as<uint64_t>(element, name, fallback);
    case V::FLOAT: return read_as<float>(element, name, fallback);
    case V::DOUBLE: return read_as<double>(element, name, fallback);
    case V::STRING: return read_as<Rml::String>(element, name, fallback);
    case V::VECTOR2: return read_as<Rml::Vector2f>(element, name, fallback);
    case V::VECTOR3: return read_as<Rml::Vector3f>(element, name, fallback);
    case V::VECTOR4: return read_as<Rml::Vector4f>(element, name, fallback);
    case V::COLOURB: return read_as<Rml::Colourb>(element, name, fallback);
    case V::COLOURF: return read_as<Rml::Colourf>(element, name, fallback);
    case V::COLORSTOPLIST: return read_as<Rml::ColorStopList>(element, name, fallback);
    case V::BOXSHADOWLIST: return read_as<Rml::BoxShadowList>(element, name, fallback);
    default: throw std::runtime_error("Unsupported attribute type.");
    }
}

} // namespace sharp
