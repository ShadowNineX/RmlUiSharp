#pragma once

class DynamicDataTreeNode final : public Rml::VariableDefinition {
public:
    using Kind = Rml::DataVariableType;

    struct PathEntry {
        const char* name;
        int32_t index;
    };
    using Send = int (*)(void*, const VariantData*);
    using Access = int64_t (*)(int64_t, const PathEntry*, int32_t, int32_t, const VariantData*, void*, Send);

    DynamicDataTreeNode(Kind kind, int64_t token, Access access)
        : VariableDefinition(kind), token(token), callback(access) {}

    Rml::DataVariable variable() { return {this, this}; }

    bool Get(void*, Rml::Variant& value) override {
        return Type() == Kind::Scalar && RegisteredScalarDefinition::read_variant(value, [&](Rml::Variant& copy) {
            return access(Operation::Read, nullptr, nullptr, &copy, VariantData::assign) != 0;
        });
    }

    bool Set(void*, const Rml::Variant& value) override {
        return Type() == Kind::Scalar && RegisteredScalarDefinition::write_variant(value, [&](const VariantData* wire) {
            return access(Operation::Write, nullptr, wire) != 0;
        });
    }

    int Size(void*) override {
        if (Type() != Kind::Array) return 0;
        const int64_t length = access(Operation::Size);
        return length > 0 && length <= int64_t(INT32_MAX) + 1 ? int(length - 1) : 0;
    }

    Rml::DataVariable Child(void* ptr, const Rml::DataAddressEntry& address) override {
        if (Type() == Kind::Array) {
            if (address.name == "size") return Rml::MakeLiteralIntVariable(Size(ptr));
            if (address.index < 0) return {};
        } else if (Type() != Kind::Struct || address.index >= 0 || !is_data_map_key(address.name)) {
            return {};
        }
        if (depth == max_depth) return {};
        const auto result = access(Operation::Find, &address);
        if (result < 1 || result > 3) return {};
        const auto kind = static_cast<Kind>(result - 1);
        const auto key = std::make_pair(address.index, address.name);
        const auto found = children.find(key);
        const auto index = static_cast<size_t>(kind);
        if (found != children.end() && found->second[index]) return found->second[index]->variable();
        if (root->node_count == max_nodes) return {};
        auto next = std::unique_ptr<DynamicDataTreeNode>(new DynamicDataTreeNode(*this, kind, address));
        auto variable = next->variable();
        children[key][index] = std::move(next);
        ++root->node_count;
        return variable;
    }

    Rml::StringList ReflectMemberNames() override {
        Rml::StringList names;
        if (Type() == Kind::Struct && !access(Operation::Reflect, nullptr, nullptr, &names, append_name)) names.clear();
        return names;
    }

private:
    enum class Operation : int32_t { Find, Size, Read, Write, Reflect };
    static constexpr int32_t max_depth = 64;
    static constexpr size_t max_nodes = 65'536;
    const int64_t token;
    const Access callback;
    DynamicDataTreeNode* const root = this;
    const DynamicDataTreeNode* const parent = nullptr;
    const Rml::DataAddressEntry entry{-1};
    const int32_t depth = 0;
    size_t node_count = 1;
    // RmlUi can retain a DataVariable and reflects through its definition without a data pointer.
    // Keep definitions alive per path and kind while resolving all values against the current tree.
    std::map<std::pair<int, Rml::String>, std::array<std::unique_ptr<DynamicDataTreeNode>, 3>> children;

    DynamicDataTreeNode(DynamicDataTreeNode& owner, Kind kind, const Rml::DataAddressEntry& entry)
        : VariableDefinition(kind), token(owner.token), callback(owner.callback), root(owner.root), parent(&owner),
          entry(entry), depth(owner.depth + 1) {}

    int64_t access(Operation operation, const Rml::DataAddressEntry* child = nullptr, const VariantData* input = nullptr,
                   void* destination = nullptr, Send send = nullptr) const {
        PathEntry entries[max_depth];
        for (auto node = this; node->parent; node = node->parent)
            entries[node->depth - 1] = view(node->entry);
        if (child) entries[depth] = view(*child);
        return callback(token, entries, depth + (child ? 1 : 0), static_cast<int32_t>(operation), input, destination, send);
    }

    static PathEntry view(const Rml::DataAddressEntry& entry) {
        return {entry.index < 0 ? entry.name.c_str() : nullptr, entry.index};
    }

    static int append_name(void* destination, const VariantData* wire) noexcept {
        try {
            auto& names = *static_cast<Rml::StringList*>(destination);
            Rml::Variant value;
            if (names.size() == max_nodes || wire->type != Rml::Variant::STRING || !VariantData::assign(&value, wire)) return 0;
            names.push_back(value.GetReference<Rml::String>());
            return 1;
        } catch (...) { return 0; }
    }
};
