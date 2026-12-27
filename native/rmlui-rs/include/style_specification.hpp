#pragma once

#include "animation.hpp"
#include "styles.hpp"
#include <Core/PropertyShorthandDefinition.h>
#include <RmlUi/Core/PropertyIdSet.h>
#include <array>
#include <limits>
#include <unordered_map>

namespace sharp {
using Specification = Rml::StyleSheetSpecification;
using PropertyIds = std::array<uint8_t, 128>;
static_assert(size_t(Rml::PropertyId::MaxNumIds) == std::tuple_size_v<PropertyIds>);

inline const Rml::PropertyDefinition* property_definition(int id) {
    if (id <= 0 || id >= int(Rml::PropertyId::MaxNumIds)) return nullptr;
    return Specification::GetProperty(Rml::PropertyId(id));
}

inline const Rml::ShorthandDefinition* shorthand_definition(int id) {
    if (id <= 0 || id >= int(Rml::ShorthandId::MaxNumIds)) return nullptr;
    return Specification::GetShorthand(Rml::ShorthandId(id));
}

inline bool has_shorthand(int id) { return shorthand_definition(id) != nullptr; }

inline int64_t copy_ids(const Rml::PropertyIdSet& ids, PropertyIds& result) {
    size_t index = 0;
    for (auto id : ids) result.at(index++) = uint8_t(id);
    return int64_t(index);
}

// Property definitions and parser-owned values are valid only within one RmlUi session.
class ParsedProperties {
    std::unordered_map<int64_t, Rml::Property> entries;
    int64_t next = 0;

    const Rml::Property& get(int64_t handle) const {
        auto it = entries.find(handle);
        if (it == entries.end()) throw std::invalid_argument("The parsed property is no longer available.");
        return it->second;
    }

public:
    void clear() { entries.clear(); }
    void release(int64_t handle) { entries.erase(handle); }

    int64_t parse(int id, rust::Str text, WriteProperty write, uintptr_t destination) {
        const auto* definition = property_definition(id);
        Rml::Property value;
        if (!definition || !definition->ParseValue(value, Rml::String(text.data(), text.size()))) return 0;
        send_property(write, destination, Specification::GetPropertyName(definition->GetId()), value);
        if (next == std::numeric_limits<int64_t>::max()) throw std::overflow_error("No parsed property handles remain.");
        entries.emplace(++next, std::move(value));
        return next;
    }

    void apply(Rml::Element& element, int64_t handle) const {
        const auto& property = get(handle);
        if (!element.SetProperty(property.definition->GetId(), property))
            throw std::runtime_error("RmlUi rejected the parsed property.");
    }

    bool animate(Rml::Element& element, int64_t target, int64_t start, float seconds, int incoming, int outgoing,
                 size_t callback, int iterations, bool alternate, float delay, bool key) const {
        const auto& value = get(target);
        const auto id = value.definition->GetId();
        const auto* initial = start ? &get(start) : nullptr;
        if (initial && initial->definition != value.definition)
            throw std::invalid_argument("Animation endpoints must have the same property definition.");
        check_animation(seconds, delay, iterations);
        const auto tween = make_tween(incoming, outgoing, callback);
        return key ? element.AddAnimationKey(id, value, seconds, tween)
                   : element.Animate(id, value, seconds, tween, iterations, alternate, delay, initial);
    }
};
} // namespace sharp
