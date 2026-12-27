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
} // namespace sharp
