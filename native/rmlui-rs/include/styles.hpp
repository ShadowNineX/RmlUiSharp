#pragma once

#include "event.hpp"
#include <RmlUi/Core/PropertiesIteratorView.h>
#include <RmlUi/Core/PropertyDictionary.h>
#include <RmlUi/Core/StyleSheetSpecification.h>
#include <RmlUi/Core/StyleSheetTypes.h>
#include <cmath>
#include <stdexcept>
#include <type_traits>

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
using ReadStyleEffectArguments = int (*)(const Rml::PropertyDictionary*, uintptr_t, uintptr_t, uintptr_t,
    WriteProperty, uint8_t*, uint8_t*) noexcept;

struct StyleEffectDeclaration {
    const char* type;
    const Rml::PropertyDictionary* arguments;
    ReadStyleEffectArguments read_arguments;
    int32_t paint_area, named_reference;
};

struct StyleEffectSink {
    intptr_t destination;
    int (*append)(intptr_t, const StyleEffectDeclaration*);
};

inline int read_style_effect_arguments(const Rml::PropertyDictionary* values, uintptr_t properties, uintptr_t custom,
    uintptr_t shorthands, WriteProperty write, uint8_t* property_ids, uint8_t* shorthand_ids) noexcept;

inline thread_local unsigned style_effect_snapshot_depth = 0;

template<class List>
int visit_style_effect_declarations(const void* source, void* destination, size_t count) noexcept {
    if (!source || !destination || style_effect_snapshot_depth == 64) return 0;
    struct Scope {
        Scope() { ++style_effect_snapshot_depth; }
        ~Scope() { --style_effect_snapshot_depth; }
    } scope;
    try {
        const auto& list = static_cast<const List*>(source)->list;
        const auto& sink = *static_cast<const StyleEffectSink*>(destination);
        if (!sink.append || list.size() != count) return 0;
        for (const auto& item : list) {
            StyleEffectDeclaration entry{item.type.c_str(), &item.properties, read_style_effect_arguments,
                -1, 0};
            if constexpr (std::is_same_v<List, Rml::DecoratorDeclarationList>) {
                if (item.paint_area != Rml::BoxArea::Auto) entry.paint_area = int32_t(item.paint_area);
                entry.named_reference = !item.instancer;
            }
            if (!sink.append(sink.destination, &entry)) return 0;
        }
        return 1;
    } catch (...) { return 0; }
}

template<class List>
void borrow_style_effect_declarations(VariantData& value, const Rml::SharedPtr<const List>& declarations) {
    // Preserve the projection capability even for a null list (RCSS 'none').
    value.copy_items = &visit_style_effect_declarations<List>;
    if (declarations) {
        value.items = declarations.get();
        value.item_count = declarations->list.size();
    }
}

inline void send_property(WriteProperty write, uintptr_t destination, const Rml::String& name, const Rml::Property& property,
                          const Rml::String& text) {
    const auto numeric = property.GetNumericValue();
    const auto* source = property.source.get();
    auto value = VariantData::from(property.value, name.c_str());
    if (value.type == Rml::Variant::DECORATORSPTR)
        borrow_style_effect_declarations(value, property.value.GetReference<Rml::DecoratorsPtr>());
    else if (value.type == Rml::Variant::FILTERSPTR)
        borrow_style_effect_declarations(value, property.value.GetReference<Rml::FiltersPtr>());
    const StylePropertyData data{value, text.c_str(),
        source ? source->path.c_str() : nullptr, source ? source->rule_name.c_str() : nullptr, source ? source->line_number : 0,
        int(property.unit), property.specificity, property.parser_index, numeric.number, int(numeric.unit)};
    if (!write(destination, &data))
        throw std::runtime_error("Could not return a style property.");
}

inline void send_property(WriteProperty write, uintptr_t destination, const Rml::String& name, const Rml::Property& property) {
    send_property(write, destination, name, property, property.ToString());
}

inline int read_style_effect_arguments(const Rml::PropertyDictionary* values, uintptr_t properties, uintptr_t custom,
    uintptr_t shorthands, WriteProperty write, uint8_t* property_ids, uint8_t* shorthand_ids) noexcept {
    if (!values || !write || !property_ids || !shorthand_ids) return 0;
    try {
        const auto& ordinary = values->GetProperties();
        const auto& variable = values->GetVarShorthands();
        if (ordinary.size() > size_t(Rml::PropertyId::MaxNumIds) || variable.size() > size_t(Rml::ShorthandId::MaxNumIds))
            return 0;

        size_t index = 0;
        for (const auto& [id, value] : ordinary) {
            property_ids[index++] = uint8_t(id);
            send_property(write, properties, "", value);
        }
        for (const auto& [name, value] : values->GetCustomProperties())
            send_property(write, custom, name, value);
        index = 0;
        for (const auto& [id, value] : variable) {
            shorthand_ids[index++] = uint8_t(id);
            send_property(write, shorthands, "", value);
        }
        return 1;
    } catch (...) { return 0; }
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
