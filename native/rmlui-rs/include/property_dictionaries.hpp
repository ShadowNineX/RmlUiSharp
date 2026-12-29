#pragma once

#include "stylesheets.hpp"
#include <limits>
#include <optional>

namespace sharp {
inline bool parse_declaration_by_id(const Rml::PropertySpecification& specification, Rml::PropertyDictionary& properties,
                                    int id, bool shorthand, const Rml::String& value) {
    if (shorthand)
        return id > 0 && id < int(Rml::ShorthandId::MaxNumIds) &&
               specification.ParseShorthandDeclaration(properties, Rml::ShorthandId(id), value);
    return id > 0 && id < int(Rml::PropertyId::MaxNumIds) &&
           specification.ParsePropertyDeclaration(properties, Rml::PropertyId(id), value);
}

class PropertyDictionaries {
    struct Entry {
        Rml::PropertyDictionary properties;
        const Rml::PropertySpecification* local_specification;

        const Rml::PropertySpecification& specification() const {
            return local_specification ? *local_specification : Specification::GetPropertySpecification();
        }
    };
    std::unordered_map<int64_t, Entry> dictionaries;
    int64_t next = 0;

    struct Key {
        Rml::PropertyId property = Rml::PropertyId::Invalid;
        Rml::ShorthandId shorthand = Rml::ShorthandId::Invalid;

        bool is_custom() const {
            return property == Rml::PropertyId::Invalid && shorthand == Rml::ShorthandId::Invalid;
        }
    };

    static Key resolve_key(const Entry& entry, const Rml::String& name) {
        if (const auto* local = entry.local_specification) {
            if (const auto* property = local->GetProperty(name)) return {property->GetId()};
            if (const auto* shorthand = local->GetShorthand(name)) return {Rml::PropertyId::Invalid, shorthand->id};
            return {};
        }
        auto property = Specification::GetPropertyId(name);
        if (property != Rml::PropertyId::Invalid) return {property};
        return {property, Specification::GetShorthandId(name)};
    }

    static std::optional<Key> resolve_id(int id, bool shorthand) {
        if (id <= 0) return std::nullopt;
        if (shorthand && id < int(Rml::ShorthandId::MaxNumIds))
            return Key{Rml::PropertyId::Invalid, Rml::ShorthandId(id)};
        if (!shorthand && id < int(Rml::PropertyId::MaxNumIds))
            return Key{Rml::PropertyId(id)};
        return std::nullopt;
    }

    static void require_local(const Entry& entry) {
        if (!entry.local_specification) throw std::invalid_argument("Expected a local property dictionary.");
    }

    static const Rml::Property* find(const Rml::PropertyDictionary& dictionary, Key key, const Rml::String& name) {
        if (key.property != Rml::PropertyId::Invalid) return dictionary.GetProperty(key.property);
        if (key.shorthand != Rml::ShorthandId::Invalid) return dictionary.GetVarShorthand(key.shorthand);
        return dictionary.GetCustomProperty(name);
    }

    static bool remove_entry(Rml::PropertyDictionary& dictionary, Key key, const Rml::String& name) {
        if (key.property != Rml::PropertyId::Invalid) {
            if (!dictionary.GetProperty(key.property)) return false;
            dictionary.RemoveProperty(key.property);
            return true;
        }
        if (key.shorthand != Rml::ShorthandId::Invalid) return dictionary.RemoveVarShorthand(key.shorthand);
        return dictionary.RemoveCustomProperty(name);
    }

    static bool copy_entry(Rml::PropertyDictionary& target, const Rml::PropertyDictionary& source,
                           Key key, const Rml::String& name) {
        const auto* value = find(source, key, name);
        if (!value) return false;
        auto result = target;
        if (key.property != Rml::PropertyId::Invalid) result.SetProperty(key.property, *value);
        else if (key.shorthand != Rml::ShorthandId::Invalid) result.SetVarShorthand(key.shorthand, *value);
        else result.SetCustomProperty(name, *value);
        target = std::move(result);
        return true;
    }

    int64_t store(Entry dictionary) {
        if (next == (std::numeric_limits<int64_t>::max)()) throw std::overflow_error("No property dictionary handles remain.");
        dictionaries.emplace(++next, std::move(dictionary));
        return next;
    }

    Rml::PropertyDictionary& matching_properties(int64_t target, const Entry& source) {
        auto& current = dictionaries.at(target);
        if (current.local_specification != source.local_specification)
            throw std::invalid_argument("Property dictionaries belong to different specifications.");
        return current.properties;
    }

    static void validate_offset(const Rml::PropertyDictionary& source, int offset) {
        const auto check = [offset](const auto& map) {
            for (const auto& pair : map) {
                const int64_t shifted = int64_t(pair.second.specificity) + offset;
                if (shifted < (std::numeric_limits<int>::min)() || shifted > (std::numeric_limits<int>::max)())
                    throw std::out_of_range("Property specificity offset overflows a native integer.");
            }
        };
        check(source.GetProperties());
        check(source.GetCustomProperties());
        check(source.GetVarShorthands());
    }

public:
    Rml::PropertyDictionary& global_at(int64_t id) {
        auto& entry = dictionaries.at(id);
        if (entry.local_specification) throw std::invalid_argument("Expected a global property dictionary.");
        return entry.properties;
    }

    const Rml::PropertyDictionary& local_at(int64_t id) const {
        const auto& entry = dictionaries.at(id);
        require_local(entry);
        return entry.properties;
    }

    void clear() { dictionaries.clear(); }
    int64_t create(const Rml::PropertySpecification* local_specification = nullptr) {
        return store({{}, local_specification});
    }
    void release(int64_t id) { dictionaries.erase(id); }
    int64_t count(int64_t id) const { return dictionaries.at(id).properties.GetNumProperties(); }
    bool empty(int64_t id) const { return dictionaries.at(id).properties.Empty(); }
    void clear_entries(int64_t id) { dictionaries.at(id).properties.Clear(); }

    int64_t prepare_parse(int64_t id, const Rml::String& name, const Rml::String& value) {
        auto result = dictionaries.at(id);
        if (!result.specification().ParsePropertyDeclaration(result.properties, name, value)) return 0;
        return store(std::move(result));
    }

    int64_t prepare_parse_id(int64_t id, int key, bool shorthand, const Rml::String& value) {
        auto result = dictionaries.at(id);
        if (!parse_declaration_by_id(result.specification(), result.properties, key, shorthand, value)) return 0;
        return store(std::move(result));
    }

    void set_defaults(int64_t id) {
        auto& current = dictionaries.at(id);
        auto result = current.properties;
        current.specification().SetPropertyDefaults(result);
        current.properties = std::move(result);
    }

    Rml::String format(int64_t id, bool include_names, char delimiter) const {
        const auto& entry = dictionaries.at(id);
        return entry.specification().PropertiesToString(entry.properties, include_names, delimiter);
    }

    void replace(int64_t target, int64_t source) {
        if (target == source) return;
        auto& incoming = dictionaries.at(source);
        auto& current = matching_properties(target, incoming);
        current = std::move(incoming.properties);
    }

    void set(int64_t target, const Rml::Property& property) {
        auto& current = global_at(target);
        auto result = current;
        result.SetProperty(property.definition->GetId(), property);
        current = std::move(result);
    }

    void read(int64_t target, const Rml::String& name, WriteProperty write, uintptr_t destination) const {
        const auto& entry = dictionaries.at(target);
        auto key = resolve_key(entry, name);
        const auto* value = find(entry.properties, key, name);
        if (!value) return;
        const Rml::String empty_name;
        const auto& reported_name = entry.local_specification && !key.is_custom() ? empty_name : name;
        send_property(write, destination, reported_name, *value);
    }

    void read_local_id(int64_t target, int id, bool shorthand, WriteProperty write, uintptr_t destination) const {
        const auto& dictionary = local_at(target);
        if (const auto key = resolve_id(id, shorthand)) {
            if (const auto* value = find(dictionary, *key, ""))
                send_property(write, destination, "", *value);
        }
    }

    bool remove(int64_t target, const Rml::String& name) {
        auto& entry = dictionaries.at(target);
        return remove_entry(entry.properties, resolve_key(entry, name), name);
    }

    bool remove_local_id(int64_t target, int id, bool shorthand) {
        auto& entry = dictionaries.at(target);
        require_local(entry);
        const auto key = resolve_id(id, shorthand);
        return key && remove_entry(entry.properties, *key, "");
    }

    bool copy(int64_t target, int64_t source, const Rml::String& name) {
        const auto& incoming = dictionaries.at(source);
        auto& current = matching_properties(target, incoming);
        return copy_entry(current, incoming.properties, resolve_key(incoming, name), name);
    }

    bool copy_local_id(int64_t target, int64_t source, int id, bool shorthand) {
        const auto& incoming = dictionaries.at(source);
        require_local(incoming);
        auto& current = matching_properties(target, incoming);
        const auto key = resolve_id(id, shorthand);
        return key && copy_entry(current, incoming.properties, *key, "");
    }

    void set_source(int64_t target, const Rml::SharedPtr<const Rml::PropertySource>& source) {
        dictionaries.at(target).properties.SetSourceOfAllProperties(source);
    }

    void import(int64_t target, int64_t source, int specificity) {
        const auto& incoming = dictionaries.at(source);
        auto& current = matching_properties(target, incoming);
        auto result = current;
        result.Import(incoming.properties, specificity);
        current = std::move(result);
    }

    void merge(int64_t target, int64_t source, int specificity_offset) {
        const auto& incoming = dictionaries.at(source);
        auto& current = matching_properties(target, incoming);
        validate_offset(incoming.properties, specificity_offset);
        auto result = current;
        result.Merge(incoming.properties, specificity_offset);
        current = std::move(result);
    }
};
} // namespace sharp
