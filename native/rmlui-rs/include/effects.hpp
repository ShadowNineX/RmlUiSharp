#pragma once

#include "style_specification.hpp"
#include <RmlUi/Core/Decorator.h>
#include <RmlUi/Core/Factory.h>
#include <RmlUi/Core/Filter.h>
#include <RmlUi/Core/FontEffectInstancer.h>

namespace sharp {
template <typename Instancer>
inline const Rml::PropertySpecification* effect_specification(Instancer* instancer) {
    return instancer ? &instancer->GetPropertySpecification() : nullptr;
}

inline const Rml::PropertySpecification* effect_specification(int kind, const Rml::String& name) {
    switch (kind) {
        case 0: return effect_specification(Rml::Factory::GetDecoratorInstancer(name));
        case 1: return effect_specification(Rml::Factory::GetFilterInstancer(name));
        case 2: return effect_specification(Rml::Factory::GetFontEffectInstancer(name));
        default: throw std::invalid_argument("Unknown effect kind.");
    }
}

inline void send_effect_properties(WriteProperty write, uintptr_t destination, const Rml::PropertyDictionary& properties, PropertyIds& ids) {
    size_t index = 0;
    for (const auto& pair : properties.GetProperties()) {
        // IDs are local to the instancer. Looking them up as global RCSS IDs would report unrelated names.
        ids.at(index++) = uint8_t(pair.first);
        send_property(write, destination, "", pair.second);
    }
}

inline void send_effect_declaration(WriteProperty write, uintptr_t destination, const Rml::PropertyDictionary& properties,
                                    PropertyIds& ids, int& property_count, int& variable_shorthand) {
    const auto& custom = properties.GetCustomProperties();
    const auto& shorthands = properties.GetVarShorthands();
    // A single declaration can add one custom property or one variable shorthand with longhand placeholders.
    if (custom.size() + shorthands.size() > 1) throw std::logic_error("Unexpected effect declaration entries.");
    send_effect_properties(write, destination, properties, ids);
    property_count = int(properties.GetProperties().size());
    variable_shorthand = 0;
    for (const auto& pair : custom) send_property(write, destination, pair.first, pair.second);
    for (const auto& pair : shorthands) {
        variable_shorthand = int(pair.first);
        send_property(write, destination, "", pair.second);
    }
}
} // namespace sharp
