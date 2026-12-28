#pragma once
#include "effects.hpp"

namespace sharp {
struct EffectPropertyDescriptor {
    const char* name;
    const char* value;
    const StyleParserDescriptor* parsers;
    size_t parser_count;
};
struct EffectPropertyView {
    const Rml::PropertyDictionary& properties;
    const std::vector<std::pair<Rml::PropertyId, Rml::String>>& names;
    static int read(const EffectPropertyView* view, uintptr_t destination, WriteProperty write) noexcept {
        try {
            for (const auto& pair : view->names) {
                if (const auto* property = view->properties.GetProperty(pair.first))
                    send_property(write, destination, pair.second, *property);
            }
            return 1;
        } catch (...) { return 0; }
    }
};

// The native instancer owns property definitions for its lifetime. A failed schema is
// destroyed before being registered with the global Factory.
template <class Instancer>
class ManagedEffectInstancer : public Instancer {
protected:
    std::vector<std::pair<Rml::PropertyId, Rml::String>> names;
    ManagedEffectInstancer(const char* shorthand_name, const EffectPropertyDescriptor* props, size_t count, int shorthand) {
        if (!props || count == 0 || count >= size_t(Rml::PropertyId::MaxNumIds))
            throw std::invalid_argument("Invalid managed effect schema.");
        Rml::String members;
        for (size_t i = 0; i < count; ++i) {
            const auto& p = props[i];
            if (!p.name || !p.value || !*p.name || Rml::String(p.name) == shorthand_name ||
                this->GetPropertySpecification().GetProperty(p.name))
                throw std::invalid_argument("Invalid or duplicate effect property.");
            StyleParserChain parsers(p.parsers, p.parser_count);
            auto& property = this->RegisterProperty(p.name, p.value);
            parsers.add_to(property);
            names.emplace_back(property.GetId(), p.name);
            if (!members.empty()) members += ',';
            members += p.name;
        }
        if (shorthand < 0 || shorthand > int(Rml::ShorthandType::Replicate) ||
            this->RegisterShorthand(shorthand_name, members, Rml::ShorthandType(shorthand)) == Rml::ShorthandId::Invalid)
            throw std::invalid_argument("Invalid effect shorthand.");
    }
};
} // namespace sharp
