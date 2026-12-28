#pragma once

#include "stylesheets.hpp"
#include <limits>

namespace sharp {
class PropertyDictionaries {
    std::unordered_map<int64_t, Rml::PropertyDictionary> dictionaries;
    int64_t next = 0;

    static const Rml::Property* find(const Rml::PropertyDictionary& dictionary, const Rml::String& name) {
        auto id = Specification::GetPropertyId(name);
        if (id != Rml::PropertyId::Invalid) return dictionary.GetProperty(id);
        auto shorthand = Specification::GetShorthandId(name);
        return shorthand != Rml::ShorthandId::Invalid ? dictionary.GetVarShorthand(shorthand) : dictionary.GetCustomProperty(name);
    }

    int64_t store(Rml::PropertyDictionary dictionary) {
        if (next == (std::numeric_limits<int64_t>::max)()) throw std::overflow_error("No property dictionary handles remain.");
        dictionaries.emplace(++next, std::move(dictionary));
        return next;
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
    Rml::PropertyDictionary& at(int64_t id) { return dictionaries.at(id); }
    void clear() { dictionaries.clear(); }
    int64_t create() { return store({}); }
    void release(int64_t id) { dictionaries.erase(id); }

    int64_t prepare_parse(int64_t id, const Rml::String& name, const Rml::String& value) {
        auto result = at(id);
        if (!Specification::ParsePropertyDeclaration(result, name, value)) return 0;
        return store(std::move(result));
    }

    int64_t prepare_parse_id(int64_t id, int key, bool shorthand, const Rml::String& value) {
        const auto& specification = Specification::GetPropertySpecification();
        auto result = at(id);
        if (shorthand) {
            if (!shorthand_definition(key) || !specification.ParseShorthandDeclaration(result, Rml::ShorthandId(key), value))
                return 0;
        } else if (!property_definition(key) || !specification.ParsePropertyDeclaration(result, Rml::PropertyId(key), value)) {
            return 0;
        }
        return store(std::move(result));
    }

    void set_defaults(int64_t id) {
        auto& current = at(id);
        auto result = current;
        Specification::GetPropertySpecification().SetPropertyDefaults(result);
        current = std::move(result);
    }

    void replace(int64_t target, int64_t source) {
        if (target != source) at(target) = std::move(at(source));
    }

    void set(int64_t target, const Rml::Property& property) {
        auto& current = at(target);
        auto result = current;
        result.SetProperty(property.definition->GetId(), property);
        current = std::move(result);
    }

    void read(int64_t target, const Rml::String& name, WriteProperty write, uintptr_t destination) {
        const auto* value = find(at(target), name);
        if (value) send_property(write, destination, name, *value);
    }

    bool remove(int64_t target, const Rml::String& name) {
        auto& dictionary = at(target);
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
        const auto* entry = find(at(source), name);
        if (!entry) return false;
        auto& current = at(target);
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
        auto& current = at(target);
        auto result = current;
        result.Import(at(source), specificity);
        current = std::move(result);
    }

    void merge(int64_t target, int64_t source, int specificity_offset) {
        const auto& incoming = at(source);
        validate_offset(incoming, specificity_offset);
        auto& current = at(target);
        auto result = current;
        result.Merge(incoming, specificity_offset);
        current = std::move(result);
    }
};
} // namespace sharp
