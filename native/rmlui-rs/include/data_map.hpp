#pragma once

// Included by data_model.hpp after DataValueDefinition.
class DataMapDefinition final : public Rml::VariableDefinition {
public:
    using Members = std::map<Rml::String, DataValue>;

    DataMapDefinition(Members values, bool writable)
        : VariableDefinition(Rml::DataVariableType::Struct), writable(writable) {
        replace(values);
    }

    Rml::DataVariable Child(void*, const Rml::DataAddressEntry& address) override {
        if (address.index >= 0) return {};
        const auto member = members.find(address.name);
        if (member == members.end()) return {};
        return {&scalar, &member->second};
    }

    Rml::StringList ReflectMemberNames() override {
        Rml::StringList names;
        names.reserve(members.size());
        for (const auto& member : members) names.push_back(member.first);
        return names;
    }

    void replace(Members& next) noexcept {
        for (auto& member : next) member.second.writable = writable;
        members.swap(next);
    }

    static int insert(void* destination, const VariantData* wire) noexcept {
        if (!destination || !wire || !wire->name) return 0;
        try {
            std::string_view key(wire->name);
            const auto letter = [](char c) { return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'); };
            if (key.empty() || !letter(key.front()) ||
                !std::all_of(key.begin() + 1, key.end(), [&](char c) {
                    return letter(c) || (c >= '0' && c <= '9') || c == '_';
                })) return 0;

            DataValue value{};
            switch (wire->type) {
            case Rml::Variant::STRING: value.kind = 0; break;
            case Rml::Variant::INT:
            case Rml::Variant::FLOAT:
            case Rml::Variant::DOUBLE: value.kind = 1; break;
            case Rml::Variant::BOOL: value.kind = 2; break;
            default: return 0;
            }
            Rml::Variant input;
            if (!VariantData::assign(&input, wire) || !value.set(input)) return 0;
            return static_cast<Members*>(destination)->emplace(Rml::String(key), std::move(value)).second;
        } catch (...) { return 0; }
    }

private:
    Members members;
    DataValueDefinition scalar;
    bool writable;
};
