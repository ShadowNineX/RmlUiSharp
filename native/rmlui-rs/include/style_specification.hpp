#pragma once

#include "animation.hpp"
#include "styles.hpp"
#include <Core/PropertyShorthandDefinition.h>
#include <RmlUi/Core/PropertyIdSet.h>
#include <array>
#include <limits>
#include <optional>
#include "services.hpp"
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

struct RcssParameter { const char* name; int32_t value; };
struct RcssResult { int32_t unit; float number; int32_t keyword; uint32_t rgba; };
using ParseRcss = int (*)(int64_t, const uint8_t*, size_t, const RcssParameter*, size_t, void*,
                         Callbacks::WriteBytes, RcssResult*);

class ManagedRcssParser final : public Rml::PropertyParser {
    int64_t token;
    ParseRcss callback;
    // RegisterProperty validates a temporary default first. Replay that exact result when
    // AddParser initializes the actual native definition, without invoking user code twice.
    mutable std::optional<std::pair<Rml::Variant, Rml::Unit>> replay;
public:
    ManagedRcssParser(int64_t token, ParseRcss callback) : token(token), callback(callback) {
        if (!callback) throw std::invalid_argument("A custom property parser requires a callback.");
    }
    void replay_default(const Rml::Property& property) { replay.emplace(property.value, property.unit); }
    void clear_replay() { replay.reset(); }
    bool ParseValue(Rml::Property& property, const Rml::String& value, const Rml::ParameterMap& parameters) const override {
        if (replay) {
            property.value = replay->first;
            property.unit = replay->second;
            replay.reset();
            return true;
        }
        std::vector<RcssParameter> args;
        args.reserve(parameters.size());
        for (const auto& pair : parameters) args.push_back({pair.first.c_str(), pair.second});
        Rml::String text;
        RcssResult result{};
        if (!callback(token, reinterpret_cast<const uint8_t*>(value.data()), value.size(), args.data(), args.size(),
                      &text, append_bytes, &result)) return false;
        const auto unit = Rml::Unit(result.unit);
        switch (unit) {
        case Rml::Unit::STRING: property.value = std::move(text); break;
        case Rml::Unit::KEYWORD: property.value = result.keyword; break;
        case Rml::Unit::COLOUR:
            property.value = Rml::Colourb(Rml::byte(result.rgba), Rml::byte(result.rgba >> 8),
                                          Rml::byte(result.rgba >> 16), Rml::byte(result.rgba >> 24));
            break;
        default:
            if (!std::isfinite(result.number) || result.unit <= 0 ||
                (result.unit & ~int(Rml::Unit::NUMERIC)) != 0 ||
                (result.unit & (result.unit - 1)) != 0) return false;
            property.value = result.number;
            break;
        }
        property.unit = unit;
        return true;
    }
};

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
