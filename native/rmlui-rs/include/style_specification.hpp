#pragma once

#include "animation.hpp"
#include "flex_shorthand.hpp"
#include "styles.hpp"
#include <Core/PropertyShorthandDefinition.h>
#include <RmlUi/Core/Animation.h>
#include <RmlUi/Core/PropertyIdSet.h>
#include <RmlUi/Core/StringUtilities.h>
#include <algorithm>
#include <array>
#include <charconv>
#include <cctype>
#include <limits>
#include <optional>
#include <string_view>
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

// Callback declarations use a separate array so the wire entries keep their existing layout.
inline const size_t* tween_addresses(size_t input, size_t count, size_t entry_count) {
    if (count != entry_count || (count != 0 && (!input || input % alignof(size_t) != 0)))
        throw std::invalid_argument("Expected one tween address per entry.");
    return reinterpret_cast<const size_t*>(input);
}

struct TransitionAuthoringEntry {
    int32_t property_id;
    float duration, delay, reverse_adjustment_factor;
    int32_t incoming, outgoing;
};

static_assert(sizeof(TransitionAuthoringEntry) == 24);

enum class TransitionAuthoringMode : int32_t { None, All, ListedProperties };

inline Rml::Property make_transition_property(TransitionAuthoringMode mode, const TransitionAuthoringEntry* entries, size_t count,
    const size_t* callbacks = nullptr) {
    if (count != 0 && !entries) throw std::invalid_argument("Missing transition entries.");
    switch (mode) {
    case TransitionAuthoringMode::None:
        if (count != 0) throw std::invalid_argument("A none transition must have no entries.");
        break;
    case TransitionAuthoringMode::All:
        if (count != 1 || entries[0].property_id != int32_t(Rml::PropertyId::Invalid))
            throw std::invalid_argument("An all transition needs one entry without a target property.");
        break;
    case TransitionAuthoringMode::ListedProperties:
        if (count == 0) throw std::invalid_argument("A listed transition needs at least one entry.");
        break;
    default:
        throw std::invalid_argument("Unknown transition mode.");
    }

    Rml::TransitionList list(mode == TransitionAuthoringMode::None, mode == TransitionAuthoringMode::All, {});
    list.transitions.reserve(count);
    for (size_t i = 0; i < count; ++i) {
        const auto& entry = entries[i];
        if (mode == TransitionAuthoringMode::ListedProperties && !property_definition(entry.property_id))
            throw std::invalid_argument("A listed transition's target property must be registered.");
        if (!std::isfinite(entry.duration) || entry.duration <= 0 || !std::isfinite(entry.delay) ||
            !std::isfinite(entry.reverse_adjustment_factor) || entry.reverse_adjustment_factor < 0 ||
            entry.reverse_adjustment_factor > 1)
            throw std::invalid_argument("Invalid transition timing or reversal factor.");
        list.transitions.push_back({Rml::PropertyId(entry.property_id), make_tween(entry.incoming, entry.outgoing, callbacks ? callbacks[i] : 0),
            entry.duration, entry.delay, entry.reverse_adjustment_factor});
    }

    Rml::Property property;
    property.value = std::move(list);
    property.unit = Rml::Unit::TRANSITION;
    property.definition = Specification::GetProperty(Rml::PropertyId::Transition);
    if (!property.definition) throw std::runtime_error("The transition property is not registered.");
    property.parser_index = property.definition->GetDefaultValue()->parser_index;
    return property;
}

// Keyframe names are UTF-8 byte ranges in a separate caller-owned buffer.
struct AnimationAuthoringEntry {
    int32_t name_offset, name_length;
    float duration, delay;
    int32_t iterations, incoming, outgoing, alternate, paused;
};

static_assert(sizeof(AnimationAuthoringEntry) == 36);

inline Rml::Property make_animation_property(const AnimationAuthoringEntry* entries, size_t count,
    const char* names, size_t names_size, const size_t* callbacks = nullptr) {
    if (count != 0 && (!entries || !names)) throw std::invalid_argument("Missing animation entries or names.");

    Rml::AnimationList list;
    list.reserve(count);
    for (size_t i = 0; i < count; ++i) {
        const auto& entry = entries[i];
        if (entry.name_offset < 0 || entry.name_length <= 0 ||
            size_t(entry.name_offset) > names_size || size_t(entry.name_length) > names_size - size_t(entry.name_offset))
            throw std::invalid_argument("Invalid animation name range.");
        const auto* name = names + entry.name_offset;
        const auto identifier_char = [](char value) {
            // Match RmlUi 6.3's @keyframes identifier check.
            return (value >= 'a' && value <= 'z') || (value >= 'A' && value <= 'Z') ||
                (value >= '0' && value <= '9') || value == '-' || value == '_';
        };
        if (!std::all_of(name, name + entry.name_length, identifier_char))
            throw std::invalid_argument("Invalid @keyframes identifier.");
        check_animation(entry.duration, entry.delay, entry.iterations);
        if (entry.alternate < 0 || entry.alternate > 1 || entry.paused < 0 || entry.paused > 1)
            throw std::invalid_argument("Invalid animation playback flags.");

        Rml::Animation animation;
        animation.name.assign(name, size_t(entry.name_length));
        animation.duration = entry.duration;
        animation.delay = entry.delay;
        animation.num_iterations = entry.iterations;
        animation.tween = make_tween(entry.incoming, entry.outgoing, callbacks ? callbacks[i] : 0);
        animation.alternate = entry.alternate != 0;
        animation.paused = entry.paused != 0;
        list.push_back(std::move(animation));
    }

    Rml::Property property;
    property.value = std::move(list);
    property.unit = Rml::Unit::ANIMATION;
    property.definition = Specification::GetProperty(Rml::PropertyId::Animation);
    if (!property.definition) throw std::runtime_error("The animation property is not registered.");
    property.parser_index = property.definition->GetDefaultValue()->parser_index;
    return property;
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

inline void write_shorthand_item(const Rml::ShorthandItem& item, std::array<uint8_t, 4>& result) {
    // Read only the active member of the native ID union.
    result = {0, 0, uint8_t(item.optional), uint8_t(item.repeats)};
    if (item.type == Rml::ShorthandItemType::Property) result[0] = uint8_t(item.property_id);
    else if (item.type == Rml::ShorthandItemType::Shorthand) result[1] = uint8_t(item.shorthand_id);
    else throw std::runtime_error("Invalid shorthand item.");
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
    mutable bool callback_failed = false;
public:
    ManagedRcssParser(int64_t token, ParseRcss callback) : token(token), callback(callback) {
        if (!callback) throw std::invalid_argument("A custom property parser requires a callback.");
    }
    bool callback_failed_last_parse() const { return callback_failed; }
    void add_with_replayed_default(Rml::PropertyDefinition& definition, const Rml::String& name,
                                   const Rml::String& parameters, const Rml::Property& property) {
        replay.emplace(property.value, property.unit);
        try { definition.AddParser(name, parameters); }
        catch (...) { replay.reset(); throw; }
        replay.reset();
    }
    bool ParseValue(Rml::Property& property, const Rml::String& value, const Rml::ParameterMap& parameters) const override {
        callback_failed = false;
        if (replay) {
            property.value = replay->first;
            property.unit = replay->second;
            replay.reset();
            return property.unit != Rml::Unit::UNKNOWN;
        }
        std::vector<RcssParameter> args;
        args.reserve(parameters.size());
        for (const auto& pair : parameters) args.push_back({pair.first.c_str(), pair.second});
        Rml::String text;
        RcssResult result{};
        const auto status = callback(token, reinterpret_cast<const uint8_t*>(value.data()), value.size(), args.data(), args.size(),
                                     &text, append_bytes, &result);
        callback_failed = status < 0;
        if (callback_failed) Rml::SharpFlexShorthand::ReportParserFailure();
        if (status <= 0) return false;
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

inline void validate_flex_shorthand(const Rml::PropertySpecification& specification, const Rml::StringList& members) {
    constexpr std::array<const char*, 3> omitted = {"1", "1", "0"};
    constexpr std::array<const char*, 3> none = {"0", "0", "auto"};
    if (members.size() != omitted.size())
        throw std::invalid_argument("A Flex shorthand requires exactly three longhands.");

    std::array<const Rml::PropertyDefinition*, omitted.size()> definitions{};
    for (size_t i = 0; i < definitions.size(); ++i) {
        const auto* definition = specification.GetProperty(members[i]);
        if (!definition || std::find(definitions.begin(), definitions.begin() + i, definition) != definitions.begin() + i)
            throw std::invalid_argument("Flex requires three distinct plain longhands.");
        definitions[i] = definition;
    }

    const auto failure_version = Rml::SharpFlexShorthand::ParserFailureVersion();
    for (size_t i = 0; i < definitions.size(); ++i) {
        Rml::Property value;
        if (!definitions[i]->ParseValue(value, omitted[i]) ||
            Rml::SharpFlexShorthand::ParserFailureVersion() != failure_version ||
            !definitions[i]->ParseValue(value, none[i]) ||
            Rml::SharpFlexShorthand::ParserFailureVersion() != failure_version)
            throw std::invalid_argument("A Flex longhand rejected a required default: " + members[i]);
    }
}

struct StyleParserDescriptor { const char* name; const char* parameters; };

inline bool parse_style_parser_parameter(std::string_view text, int& value) {
    while (!text.empty() && std::isspace(static_cast<unsigned char>(text.front()))) text.remove_prefix(1);
    while (!text.empty() && std::isspace(static_cast<unsigned char>(text.back()))) text.remove_suffix(1);
    if (text.empty()) return false;
    // from_chars accepts a leading minus but the native parser also accepts plus.
    if (text.front() == '+') {
        text.remove_prefix(1);
        if (text.empty() || text.front() < '0' || text.front() > '9') return false;
    }
    const auto* end = text.data() + text.size();
    const auto result = std::from_chars(text.data(), end, value);
    return result.ec == std::errc{} && result.ptr == end;
}

inline void validate_style_parser_parameters(const Rml::String& parameters) {
    Rml::StringList entries;
    Rml::StringUtilities::ExpandString(entries, parameters);
    int value = 0;
    for (const auto& entry : entries) {
        const auto equal = entry.find('=');
        if (equal != Rml::String::npos && !parse_style_parser_parameter(std::string_view(entry).substr(equal + 1), value))
            throw std::invalid_argument("Invalid property parser parameter: " + entry);
        // PropertyDefinition::AddParser increments even after the last parameter.
        if (value == std::numeric_limits<int>::max())
            throw std::invalid_argument("Property parser parameter exceeds the native increment range: " + entry);
        ++value;
    }
}

inline void append_style_parser(Rml::PropertyDefinition& definition, const Rml::String& name, const Rml::String& parameters) {
    // AddParser inserts before parsing an unparsed default. Keep mutation free of parser callbacks.
    if (definition.GetDefaultValue()->unit == Rml::Unit::UNKNOWN)
        throw std::invalid_argument("Cannot append a parser to a property with an unparsed default.");
    if (!Specification::GetParser(name))
        throw std::invalid_argument("Unknown property parser: " + name);
    validate_style_parser_parameters(parameters);
    definition.AddParser(name, parameters);
}

class StyleParserChain {
    struct Binding {
        Rml::String name;
        Rml::String parameters;
        ManagedRcssParser* custom;
        std::optional<Rml::Property> default_result;
    };
    std::vector<Binding> parsers;

public:
    StyleParserChain(const StyleParserDescriptor* descriptors, size_t count) {
        if (!descriptors || count == 0 || count > size_t(std::numeric_limits<int>::max()))
            throw std::invalid_argument("A style property requires a nonempty parser chain.");
        parsers.reserve(count);
        for (const auto& descriptor : Rml::Span<const StyleParserDescriptor>(descriptors, count)) {
            if (!descriptor.name || !descriptor.parameters) throw std::invalid_argument("Invalid style parser binding.");
            Rml::String name = descriptor.name, parameters = descriptor.parameters;
            auto* parser = Specification::GetParser(name);
            if (!parser) throw std::invalid_argument("Unknown property parser: " + name);
            validate_style_parser_parameters(parameters);
            parsers.push_back({std::move(name), std::move(parameters), dynamic_cast<ManagedRcssParser*>(parser), {}});
        }
    }

    void add_to(Rml::PropertyDefinition& definition, bool record_default = false) {
        for (auto& parser : parsers) {
            const bool parses_managed_default = parser.custom && definition.GetDefaultValue()->unit == Rml::Unit::UNKNOWN;
            definition.AddParser(parser.name, parser.parameters);
            if (parses_managed_default) {
                if (parser.custom->callback_failed_last_parse()) throw std::runtime_error("A property parser failed while parsing its default.");
                if (record_default) parser.default_result = *definition.GetDefaultValue();
            }
        }
        if (definition.GetDefaultValue()->unit == Rml::Unit::UNKNOWN)
            throw std::invalid_argument("The property parsers rejected the default value.");
    }

    void replay_on(Rml::PropertyDefinition& definition) const {
        for (const auto& parser : parsers) {
            if (parser.default_result) parser.custom->add_with_replayed_default(definition, parser.name, parser.parameters, *parser.default_result);
            else definition.AddParser(parser.name, parser.parameters);
        }
    }
};

inline int64_t register_property_parser_chain(const Rml::String& key, const Rml::String& value,
    const StyleParserDescriptor* descriptors, size_t count, bool inherited, bool layout, Rml::RelativeTarget relative,
    Rml::PropertySpecification* local = nullptr, Rml::PropertyId local_id = Rml::PropertyId::Invalid) {
    StyleParserChain parsers(descriptors, count);
    Rml::PropertyDefinition probe(Rml::PropertyId::Invalid, value, inherited, layout);
    parsers.add_to(probe, true);
    auto& definition = local ? local->RegisterProperty(key, value, inherited, layout, local_id)
                             : Specification::RegisterProperty(key, value, inherited, layout);
    parsers.replay_on(definition);
    return int64_t(definition.SetRelativeTarget(relative).GetId());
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
    const Rml::Property& value(int64_t handle) const { return get(handle); }

    int64_t parse(int id, rust::Str text, WriteProperty write, uintptr_t destination) {
        const auto* definition = property_definition(id);
        Rml::Property value;
        if (!definition || !definition->ParseValue(value, Rml::String(text.data(), text.size()))) return 0;
        return retain(std::move(value), write, destination);
    }

    int64_t retain(Rml::Property value, WriteProperty write, uintptr_t destination) {
        send_property(write, destination, Specification::GetPropertyName(value.definition->GetId()), value);
        if (next == std::numeric_limits<int64_t>::max()) throw std::overflow_error("No parsed property handles remain.");
        entries.emplace(++next, std::move(value));
        return next;
    }

    int64_t retain_concrete(const Rml::Property* value, const Rml::PropertyDefinition& definition,
                            WriteProperty write, uintptr_t destination) {
        if (!value || value->unit == Rml::Unit::VAR_EXPRESSION || value->unit == Rml::Unit::SHORTHAND_PLACEHOLDER) return 0;
        auto copy = *value;
        copy.definition = &definition;
        return retain(std::move(copy), write, destination);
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
