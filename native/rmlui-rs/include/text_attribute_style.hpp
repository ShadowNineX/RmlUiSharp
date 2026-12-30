#pragma once

#include "ElementStyle.h"
#include <RmlUi/Core/Property.h>

namespace sharp {

inline const Rml::SharedPtr<const Rml::PropertySource>& text_attribute_source() {
    // Keep an ownership marker through Property copies while exposing a null RCSS source.
    static const Rml::SharedPtr<const Rml::PropertySource> source(nullptr, [](const Rml::PropertySource*) noexcept {});
    return source;
}

inline Rml::Property mark_text_attribute_style(Rml::Property property) {
    property.source = text_attribute_source();
    return property;
}

inline bool is_text_attribute_style(const Rml::Property& property) {
    if (property.source || property.source.use_count() == 0) return false;
    const auto& source = text_attribute_source();
    return !property.source.owner_before(source) && !source.owner_before(property.source);
}

inline bool set_authored_inline_property(Rml::ElementStyle& style, Rml::PropertyId id, const Rml::Property& property) {
    if (!is_text_attribute_style(property))
        return style.SetProperty(id, property);
    auto authored = property;
    authored.source.reset();
    return style.SetProperty(id, authored);
}

} // namespace sharp
