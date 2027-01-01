#pragma once

// Each node owns both the definition exposed through RmlUi and its data.
class DataSnapshotNode final : public Rml::VariableDefinition {
    using Kind = Rml::DataVariableType;
    using Pointer = std::unique_ptr<DataSnapshotNode>;
    using List = std::vector<Pointer>;
    using Map = std::map<Rml::String, Pointer>;
    struct LiveScalar {
        int64_t token;
        RegisteredScalarDefinition::Read read;
        RegisteredScalarDefinition::Write write;
    };
    std::variant<Rml::Variant, LiveScalar, List, Map> contents;
    const bool writable;
    bool live_root = false;

public:
    DataSnapshotNode(Rml::Variant value, bool writable)
        : VariableDefinition(Kind::Scalar), contents(std::in_place_type<Rml::Variant>, std::move(value)), writable(writable) {}
    DataSnapshotNode(List list, bool writable) : VariableDefinition(Kind::Array), contents(std::move(list)), writable(writable) {}
    DataSnapshotNode(Map map, bool writable) : VariableDefinition(Kind::Struct), contents(std::move(map)), writable(writable) {}
    explicit DataSnapshotNode(LiveScalar scalar) : VariableDefinition(Kind::Scalar), contents(scalar), writable(false) {}

    Rml::DataVariable variable() { return {this, this}; }
    bool is_writable() const { return writable; }
    bool is_live() const { return live_root; }

    bool Get(void* ptr, Rml::Variant& result) override {
        if (const auto* scalar = std::get_if<LiveScalar>(&contents)) {
            return RegisteredScalarDefinition::read_variant(result, [&](Rml::Variant& value) {
                return scalar->read(scalar->token, &value, VariantData::assign) != 0;
            });
        }
        const auto* value = std::get_if<Rml::Variant>(&contents);
        if (!value) return VariableDefinition::Get(ptr, result);
        result = *value;
        return true;
    }

    bool Set(void*, const Rml::Variant& input) override {
        if (const auto* scalar = std::get_if<LiveScalar>(&contents)) {
            return scalar->write && RegisteredScalarDefinition::write_variant(input, [&](const VariantData* value) {
                return scalar->write(scalar->token, value) != 0;
            });
        }
        auto* value = std::get_if<Rml::Variant>(&contents);
        return writable && value && RegisteredScalarDefinition::read_variant(*value, [&](Rml::Variant& copy) {
            copy = input;
            return true;
        });
    }

    int Size(void* ptr) override {
        if (const auto* items = std::get_if<List>(&contents)) return int(items->size());
        return VariableDefinition::Size(ptr);
    }

    Rml::DataVariable Child(void* ptr, const Rml::DataAddressEntry& address) override {
        if (auto* items = std::get_if<List>(&contents)) {
            if (address.name == "size") return Rml::MakeLiteralIntVariable(int(items->size()));
            if (address.index < 0 || size_t(address.index) >= items->size()) return {};
            return (*items)[address.index]->variable();
        }
        if (auto* members = std::get_if<Map>(&contents)) {
            if (address.index >= 0) return {};
            const auto item = members->find(address.name);
            return item == members->end() ? Rml::DataVariable() : item->second->variable();
        }
        return VariableDefinition::Child(ptr, address);
    }

    Rml::StringList ReflectMemberNames() override {
        const auto* members = std::get_if<Map>(&contents);
        if (!members) return VariableDefinition::ReflectMemberNames();
        Rml::StringList names;
        names.reserve(members->size());
        for (const auto& member : *members) names.push_back(member.first);
        return names;
    }

    // Both roots are known to be containers of the same kind.
    void replace_contents(DataSnapshotNode& next) noexcept {
        if (Type() == Kind::Array) std::get<List>(contents).swap(std::get<List>(next.contents));
        else std::get<Map>(contents).swap(std::get<Map>(next.contents));
    }

    static Pointer read(size_t source, size_t read, bool writable, size_t read_scalar = 0, size_t write_scalar = 0) {
        using Append = int (*)(void*, int32_t, int32_t, const VariantData*) noexcept;
        using Read = int (*)(size_t, void*, Append);
        using AppendLive = int (*)(void*, int32_t, int32_t, const VariantData*, int64_t, int32_t) noexcept;
        using ReadLive = int (*)(size_t, void*, AppendLive);
        if (!source || !read || bool(read_scalar) != bool(write_scalar) || (writable && read_scalar))
            throw std::invalid_argument("Invalid data tree snapshot callbacks.");
        Pending pending{writable, reinterpret_cast<RegisteredScalarDefinition::Read>(read_scalar),
                        reinterpret_cast<RegisteredScalarDefinition::Write>(write_scalar), {}, {}};
        const auto success = read_scalar ? reinterpret_cast<ReadLive>(read)(source, &pending, append_live)
                                         : reinterpret_cast<Read>(read)(source, &pending, append);
        if (!success || !pending.root)
            throw std::invalid_argument("Invalid data tree snapshot.");
        pending.root->live_root = read_scalar != 0;
        return std::move(pending.root);
    }

private:
    struct Pending {
        bool writable;
        RegisteredScalarDefinition::Read read;
        RegisteredScalarDefinition::Write write;
        Pointer root;
        std::vector<std::pair<DataSnapshotNode*, int>> nodes;
    };

    static Pointer make_node(int32_t kind, const VariantData& wire, bool writable) {
        if (kind == int32_t(Kind::Scalar)) {
            Rml::Variant value;
            if (!RegisteredScalarDefinition::read_variant(value, [&](Rml::Variant& copy) {
                return VariantData::assign(&copy, &wire) != 0;
            })) return {};
            return std::make_unique<DataSnapshotNode>(std::move(value), writable);
        }
        if (wire.type != Rml::Variant::NONE) return {};
        if (kind == int32_t(Kind::Array)) return std::make_unique<DataSnapshotNode>(List{}, writable);
        if (kind == int32_t(Kind::Struct)) return std::make_unique<DataSnapshotNode>(Map{}, writable);
        return {};
    }

    bool add_child(const char* key, Pointer child) {
        if (auto* items = std::get_if<List>(&contents)) {
            if (key) return false;
            items->push_back(std::move(child));
            return true;
        }
        if (auto* members = std::get_if<Map>(&contents)) {
            if (!key || !is_data_map_key(key)) return false;
            return members->emplace(key, std::move(child)).second;
        }
        return false;
    }

    static int append(void* destination, int32_t parent, int32_t kind, const VariantData* wire) noexcept {
        return append_live(destination, parent, kind, wire, 0, 0);
    }

    static int append_live(void* destination, int32_t parent, int32_t kind, const VariantData* wire,
                           int64_t token, int32_t writable) noexcept {
        constexpr int max_depth = 64;
        constexpr size_t max_nodes = 65'536;
        if (!destination || !wire) return 0;
        try {
            auto& pending = *static_cast<Pending*>(destination);
            if (pending.nodes.size() >= max_nodes) return 0;
            Pointer node;
            if (token) {
                if (token < 0 || !pending.read || kind != int32_t(Kind::Scalar) || wire->type != Rml::Variant::NONE) return 0;
                node = std::make_unique<DataSnapshotNode>(LiveScalar{token, pending.read, writable ? pending.write : nullptr});
            } else {
                if (writable) return 0;
                node = make_node(kind, *wire, pending.writable);
            }
            if (!node) return 0;
            auto* pointer = node.get();
            int depth = 1;
            if (parent == -1) {
                if (pending.root || wire->name || node->Type() == Kind::Scalar) return 0;
                pending.root = std::move(node);
            } else {
                if (parent < 0 || size_t(parent) >= pending.nodes.size()) return 0;
                const auto [owner, owner_depth] = pending.nodes[parent];
                depth = owner_depth + 1;
                if (depth > max_depth || !owner->add_child(wire->name, std::move(node))) return 0;
            }
            pending.nodes.emplace_back(pointer, depth);
            return 1;
        } catch (...) { return 0; }
    }
};
