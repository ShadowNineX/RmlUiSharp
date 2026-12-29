#pragma once

#include "stylesheets.hpp"
#include <limits>

namespace sharp {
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

    static const Rml::Property* find(const Rml::PropertyDictionary& dictionary, const Rml::String& name) {
        auto id = Specification::GetPropertyId(name);
        if (id != Rml::PropertyId::Invalid) return dictionary.GetProperty(id);
        auto shorthand = Specification::GetShorthandId(name);
        return shorthand != Rml::ShorthandId::Invalid ? dictionary.GetVarShorthand(shorthand) : dictionary.GetCustomProperty(name);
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
        if (!entry.local_specification) throw std::invalid_argument("Expected a local property dictionary.");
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
        const auto& specification = result.specification();
        if (shorthand) {
            if (key <= 0 || key >= int(Rml::ShorthandId::MaxNumIds) ||
                !specification.ParseShorthandDeclaration(result.properties, Rml::ShorthandId(key), value))
                return 0;
        } else if (key <= 0 || key >= int(Rml::PropertyId::MaxNumIds) ||
                   !specification.ParsePropertyDeclaration(result.properties, Rml::PropertyId(key), value)) {
            return 0;
        }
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

    void read(int64_t target, const Rml::String& name, WriteProperty write, uintptr_t destination) {
        const auto* value = find(global_at(target), name);
        if (value) send_property(write, destination, name, *value);
    }

    bool remove(int64_t target, const Rml::String& name) {
        auto& dictionary = global_at(target);
        auto id = Specification::GetPropertyId(name);
        if (id != Rml::PropertyId::Invalid) {
            if (!dictionary.GetProperty(id)) return false;
            dictionary.RemoveProperty(id);
            return true;
        }
        auto shorthand = Specification::GetShorthandId(name);
        return shorthand != Rml::ShorthandId::Invalid ? dictionary.RemoveVarShorthand(shorthand) : dictionary.RemoveCustomProperty(name);
    }

    bool copy(int64_t target, int64_t source, const Rml::String& name) {
        auto& current = global_at(target);
        const auto* entry = find(global_at(source), name);
        if (!entry) return false;
        auto result = current;
        auto id = Specification::GetPropertyId(name);
        auto shorthand = Specification::GetShorthandId(name);
        if (id != Rml::PropertyId::Invalid) result.SetProperty(id, *entry);
        else if (shorthand != Rml::ShorthandId::Invalid) result.SetVarShorthand(shorthand, *entry);
        else result.SetCustomProperty(name, *entry);
        current = std::move(result);
        return true;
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
