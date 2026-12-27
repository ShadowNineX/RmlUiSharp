#pragma once

#include "event.hpp"
#include <RmlUi/Core/PropertiesIteratorView.h>
#include <RmlUi/Core/PropertyDictionary.h>
#include <RmlUi/Core/StyleSheetSpecification.h>
#include <cmath>
#include <stdexcept>

namespace sharp {
// Text and variant fields point into the current property only for the duration
// of the synchronous managed callback. No reference survives a style mutation.
struct StylePropertyData {
    VariantData value;
    const char* text;
    const char* path;
    const char* rule;
    int line, unit, specificity, parser_index;
    float number;
    int numeric_unit;
};
using WriteProperty = int (*)(uintptr_t, const StylePropertyData*);

inline void send_property(WriteProperty write, uintptr_t destination, const Rml::String& name, const Rml::Property& property) {
    const auto text = property.ToString();
    const auto numeric = property.GetNumericValue();
    const auto* source = property.source.get();
    const StylePropertyData data{VariantData::from(property.value, name.c_str()), text.c_str(),
        source ? source->path.c_str() : nullptr, source ? source->rule_name.c_str() : nullptr, source ? source->line_number : 0,
        int(property.unit), property.specificity, property.parser_index, numeric.number, int(numeric.unit)};
    if (!write(destination, &data))
        throw std::runtime_error("Could not return a style property.");
}

inline void send_properties(WriteProperty write, uintptr_t destination, const Rml::PropertyMap& properties) {
    for (const auto& pair : properties)
        send_property(write, destination, Rml::StyleSheetSpecification::GetPropertyName(pair.first), pair.second);
}

inline float resolve_numeric(Rml::Element& element, float number, int unit, float base, bool length) {
    if (!std::isfinite(number) || !std::isfinite(base) || unit < 0 ||
        (unit & ~int(Rml::Unit::NUMERIC)) != 0 || (unit & (unit - 1)) != 0)
        throw std::invalid_argument("Invalid numeric style value.");
    const Rml::NumericValue value(number, Rml::Unit(unit));
    return length ? element.ResolveLength(value) : element.ResolveNumericValue(value, base);
}
} // namespace sharp
