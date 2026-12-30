#pragma once

// Included by data_model.hpp inside namespace sharp.
class DataListMapDefinition final : public Rml::VariableDefinition, private Rml::FamilyBase {
public:
    using Members = std::map<Rml::String, std::vector<double>>;
    struct Slot {
        DataListMapDefinition& definition;
        Members members;
    };

    explicit DataListMapDefinition(const Members& members) : VariableDefinition(Rml::DataVariableType::Struct) {
        if (members.empty()) throw std::invalid_argument("A data list map requires at least one member.");
        names.reserve(members.size());
        for (const auto& member : members) names.push_back(member.first);
    }

    static Rml::FamilyId allocate_family() { return static_cast<Rml::FamilyId>(GetNewId()); }

    Rml::DataVariable Child(void* ptr, const Rml::DataAddressEntry& address) override {
        if (address.index >= 0) return {};
        auto& members = static_cast<Slot*>(ptr)->members;
        const auto item = members.find(address.name);
        if (item == members.end()) return {};
        return {&array, &item->second};
    }

    Rml::StringList ReflectMemberNames() override { return names; }

    void validate(const Members& members) const {
        if (members.size() != names.size() || !std::equal(members.begin(), members.end(), names.begin(),
            [](const auto& member, const auto& name) { return member.first == name; }))
            throw std::invalid_argument("Data list map members must match its registered definition.");
    }

    static int insert(void* destination, const char* name, const double* samples, size_t count) noexcept {
        if (!destination || !name || (count && !samples) ||
            count > static_cast<size_t>(std::numeric_limits<int>::max())) return 0;
        try {
            std::string_view key(name);
            const auto letter = [](char c) { return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'); };
            if (key.empty() || !letter(key.front()) ||
                !std::all_of(key.begin() + 1, key.end(), [&](char c) {
                    return letter(c) || (c >= '0' && c <= '9') || c == '_';
                })) return 0;

            std::vector<double> values;
            if (count) {
                if (!std::all_of(samples, samples + count, [](double value) { return std::isfinite(value); })) return 0;
                values.assign(samples, samples + count);
            }
            return static_cast<Members*>(destination)->emplace(Rml::String(key), std::move(values)).second;
        } catch (...) { return 0; }
    }

private:
    class SampleDefinition final : public Rml::VariableDefinition {
    public:
        SampleDefinition() : VariableDefinition(Rml::DataVariableType::Scalar) {}
        bool Get(void* ptr, Rml::Variant& result) override {
            result = *static_cast<const double*>(ptr);
            return true;
        }
        bool Set(void*, const Rml::Variant&) override { return false; }
    };

    Rml::StringList names;
    SampleDefinition sample;
    Rml::ArrayDefinition<std::vector<double>> array{&sample};
};
