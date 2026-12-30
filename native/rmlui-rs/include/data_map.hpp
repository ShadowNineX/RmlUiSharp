#pragma once

inline bool is_data_map_key(std::string_view key) {
    const auto letter = [](char c) { return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'); };
    return !key.empty() && letter(key.front()) &&
        std::all_of(key.begin() + 1, key.end(), [&](char c) {
            return letter(c) || (c >= '0' && c <= '9') || c == '_';
        });
}

// Included by data_model.hpp after DataValueDefinition.
class DataMapDefinition final : public Rml::VariableDefinition {
public:
    using Members = std::map<Rml::String, std::variant<DataValue, Rml::Variant>>;

    DataMapDefinition(Members values, bool writable)
        : VariableDefinition(Rml::DataVariableType::Struct), exact_scalar(writable), writable(writable) {
        replace(values);
    }

    Rml::DataVariable Child(void*, const Rml::DataAddressEntry& address) override {
        if (address.index >= 0) return {};
        const auto member = members.find(address.name);
        if (member == members.end()) return {};
        if (auto* legacy = std::get_if<DataValue>(&member->second)) return {&scalar, legacy};
        return {&exact_scalar, &std::get<Rml::Variant>(member->second)};
    }

    Rml::StringList ReflectMemberNames() override {
        Rml::StringList names;
        names.reserve(members.size());
        for (const auto& member : members) names.push_back(member.first);
        return names;
    }

    void replace(Members& next) noexcept {
        for (auto& member : next) {
            if (auto* legacy = std::get_if<DataValue>(&member.second)) legacy->writable = writable;
        }
        members.swap(next);
    }

    static int insert(void* destination, const VariantData* wire) noexcept {
        if (!destination || !wire || !wire->name) return 0;
        try {
            std::string_view key(wire->name);
            if (!is_data_map_key(key)) return 0;

            using V = Rml::Variant;
            auto& members = *static_cast<Members*>(destination);
            DataValue value{};
            switch (wire->type) {
            case V::STRING: value.kind = 0; break;
            case V::INT:
            case V::FLOAT:
            case V::DOUBLE: value.kind = 1; break;
            case V::BOOL: value.kind = 2; break;
            case V::UINT: case V::INT64: case V::UINT64:
            case V::VECTOR2: case V::VECTOR3: case V::VECTOR4: case V::COLOURB: case V::COLOURF: {
                V exact;
                if (!RegisteredScalarDefinition::read_variant(exact, [&](V& value) {
                    return VariantData::assign(&value, wire) != 0;
                })) return 0;
                return members.emplace(Rml::String(key), std::move(exact)).second;
            }
            default: return 0;
            }
            V input;
            if (!VariantData::assign(&input, wire) || !value.set(input)) return 0;
            return members.emplace(Rml::String(key), std::move(value)).second;
        } catch (...) { return 0; }
    }

private:
    class ExactScalar final : public Rml::VariableDefinition {
        bool writable;
    public:
        explicit ExactScalar(bool writable) : VariableDefinition(Rml::DataVariableType::Scalar), writable(writable) {}
        bool Get(void* ptr, Rml::Variant& result) override {
            result = *static_cast<const Rml::Variant*>(ptr);
            return true;
        }
        bool Set(void* ptr, const Rml::Variant& input) override {
            if (!writable) return false;
            auto& value = *static_cast<Rml::Variant*>(ptr);
            Rml::Variant replacement;
            if (!RegisteredScalarDefinition::normalize_value(input, int(value.GetType()), replacement)) return false;
            value = std::move(replacement);
            return true;
        }
    };

    Members members;
    DataValueDefinition scalar;
    ExactScalar exact_scalar;
    bool writable;
};

class DataMapRowsDefinition final : public Rml::VariableDefinition {
public:
    using PendingRows = std::vector<DataMapDefinition::Members>;
    using Rows = std::vector<std::unique_ptr<DataMapDefinition>>;

    DataMapRowsDefinition(PendingRows entries, bool writable)
        : VariableDefinition(Rml::DataVariableType::Array), writable(writable) {
        rows = prepare(entries);
    }

    int Size(void*) override { return static_cast<int>(rows.size()); }

    Rml::DataVariable Child(void*, const Rml::DataAddressEntry& address) override {
        if (address.name == "size") return Rml::MakeLiteralIntVariable(Size(nullptr));
        if (address.index < 0 || static_cast<size_t>(address.index) >= rows.size()) return {};
        auto* row = rows[address.index].get();
        return {row, row};
    }

    Rows prepare(PendingRows& entries) const {
        if (entries.size() > static_cast<size_t>(std::numeric_limits<int>::max()))
            throw std::invalid_argument("Too many data map rows.");
        Rows prepared;
        prepared.reserve(entries.size());
        for (auto& row : entries)
            prepared.push_back(std::make_unique<DataMapDefinition>(std::move(row), writable));
        return prepared;
    }

    void replace(Rows& prepared) noexcept { rows.swap(prepared); }

    static int begin_row(void* destination) noexcept {
        if (!destination) return 0;
        auto& pending = *static_cast<PendingRows*>(destination);
        if (pending.size() >= static_cast<size_t>(std::numeric_limits<int>::max())) return 0;
        try { pending.emplace_back(); }
        catch (...) { return 0; }
        return 1;
    }

    static int insert(void* destination, const VariantData* wire) noexcept {
        if (!destination) return 0;
        auto& pending = *static_cast<PendingRows*>(destination);
        if (pending.empty()) return 0;
        return DataMapDefinition::insert(&pending.back(), wire);
    }

private:
    bool writable;
    Rows rows;
};
