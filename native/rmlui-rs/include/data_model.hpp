#pragma once

#include "services.hpp"
#include "data_scalar.hpp"
#include <RmlUi/Core/DataModelHandle.h>
#include <RmlUi/Core/Variant.h>
#include <algorithm>
#include <array>
#include <cmath>
#include <limits>
#include <map>
#include <memory>
#include <numeric>
#include <stdexcept>
#include <string>
#include <string_view>
#include <unordered_map>
#include <unordered_set>
#include <variant>
#include <vector>

namespace sharp {

struct DataValue {
    int kind;
    Rml::String text;
    double number = 0;
    bool boolean = false;
    const Callbacks* callbacks = nullptr;
    int64_t token = 0;
    bool writable = true;

    bool read(int index = 0) {
        if (!callbacks) return true;
        Rml::String next;
        int flag = 0;
        if (callbacks->read_property(token, index, &next, append_bytes, &number, &flag)) {
            text = std::move(next);
            boolean = flag != 0;
            return true;
        }
        return false;
    }

    bool write(int index = 0) {
        return !callbacks || callbacks->write_property(token, index, text.c_str(), number, boolean);
    }

    bool get(Rml::Variant& result, int index = 0) {
        if (!read(index)) return false;
        switch (kind) {
        case 0: result = text; break;
        case 1: result = number; break;
        case 2: result = boolean; break;
        }
        return true;
    }

    bool set(const Rml::Variant& input, int index = 0) {
        switch (kind) {
        case 0: if (!input.GetInto(text)) return false; break;
        case 1: {
            double next = 0;
            if (!input.GetInto(next) || !std::isfinite(next)) return false;
            number = next;
            break;
        }
        case 2: if (!input.GetInto(boolean)) return false; break;
        }
        return write(index);
    }
};

#include "data_tree.hpp"

// The same indexed callback handles scalar list entries and individual fields of a row.
// RmlUi's StructDefinition resolves member names and ArrayDefinition handles indices and size.
class IndexedValue final : public Rml::VariableDefinition {
    DataValue value;
public:
    IndexedValue(const Callbacks& callbacks, int64_t token, int kind, bool writable)
        : VariableDefinition(Rml::DataVariableType::Scalar), value{kind, {}, 0, false, &callbacks, token, writable} {
        if (kind < 0 || kind > 2) throw std::runtime_error("Invalid array member type.");
    }
    bool Get(void* ptr, Rml::Variant& result) override { return value.get(result, *static_cast<int*>(ptr)); }
    bool Set(void* ptr, const Rml::Variant& input) override {
        return value.writable && value.set(input, *static_cast<int*>(ptr));
    }
};

class DataArray {
    const Callbacks& callbacks;
    int64_t token;
    Rml::UniquePtr<Rml::VariableDefinition> item;
    Rml::ArrayDefinition<std::vector<int>> array{item.get()};
    std::vector<int> indices;
public:
    DataArray(const Callbacks& callbacks, int64_t token, Rml::UniquePtr<Rml::VariableDefinition> item)
        : callbacks(callbacks), token(token), item(std::move(item)) { refresh(); }
    Rml::DataVariable variable() { return {&array, &indices}; }
    void refresh() {
        if (!try_refresh()) throw std::runtime_error("Could not read the bound collection.");
    }
    bool try_refresh() {
        const int count = callbacks.list_size(token);
        if (count < 0) return false;
        const size_t previous = indices.size();
        indices.resize(size_t(count));
        if (indices.size() > previous)
            std::iota(indices.begin() + previous, indices.end(), int(previous));
        return true;
    }
};

// BindFunc's void callbacks discard conversion and managed callback failures.
// Propagate them so a controller cannot write after a failed read or dirty a failed write.
class DataValueDefinition final : public Rml::VariableDefinition {
public:
    DataValueDefinition() : VariableDefinition(Rml::DataVariableType::Scalar) {}
    bool Get(void* ptr, Rml::Variant& result) override { return static_cast<DataValue*>(ptr)->get(result); }
    bool Set(void* ptr, const Rml::Variant& input) override {
        auto& value = *static_cast<DataValue*>(ptr);
        return value.writable && value.set(input);
    }
};

#include "data_map.hpp"
#include "data_list_map.hpp"
#include "data_snapshot.hpp"
#include "dynamic_data_tree.hpp"

struct DataModelRegistry {
    // Null selects the native context's own default register.
    Rml::UniquePtr<Rml::DataTypeRegister> native;
    std::unordered_map<int64_t, RegisteredScalarDefinition*> scalars;
    std::unordered_map<std::string, DataListMapDefinition*> list_maps;
};

struct DataModel {
    Rml::Context* native_context;
    std::string context_name;
    std::string model_name;
    Rml::DataModelConstructor constructor;
    Rml::DataModelHandle handle;
    DataModelRegistry& registry;
    DataValueDefinition value_definition;
    std::unordered_map<std::string, std::unique_ptr<DataValue>> values;
    std::unordered_map<std::string, std::unique_ptr<DataMapDefinition>> maps;
    std::unordered_map<std::string, std::unique_ptr<DataMapRowsDefinition>> map_rows;
    std::unordered_map<std::string, std::unique_ptr<DataListMapDefinition::Slot>> list_maps;
    std::unordered_set<std::string> int_constants;
    std::unordered_map<std::string, std::unique_ptr<RegisteredScalarSlot>> registered_scalars;
    std::unordered_map<std::string, std::unique_ptr<DataArray>> arrays;
    std::unordered_map<int64_t, Rml::UniquePtr<Rml::StructDefinition>> pending_rows;
    std::unordered_map<std::string, std::unique_ptr<DataTree>> trees;
    std::unordered_map<std::string, std::unique_ptr<DataSnapshotNode>> snapshots;
    std::unordered_map<std::string, std::unique_ptr<DynamicDataTreeNode>> dynamic_trees;
    std::unordered_map<int64_t, Rml::UniquePtr<Rml::VariableDefinition>> pending_tree;

    DataModel(Rml::Context& owner, std::string context, std::string name, Rml::DataModelConstructor model,
              DataModelRegistry& registry)
        : native_context(&owner), context_name(std::move(context)), model_name(std::move(name)),
          constructor(model), handle(model.GetModelHandle()), registry(registry) {}

    bool contains(const std::string& name) const {
        return values.count(name) || maps.count(name) || map_rows.count(name) || arrays.count(name) || trees.count(name) ||
            registered_scalars.count(name) || list_maps.count(name) || int_constants.count(name) || snapshots.count(name) || dynamic_trees.count(name);
    }

    void bind_map(const std::string& name, DataMapDefinition::Members members, bool writable) {
        if (contains(name)) throw std::runtime_error("Data variable is already bound: " + name);
        auto entry = maps.emplace(name, std::make_unique<DataMapDefinition>(std::move(members), writable)).first;
        auto* definition = entry->second.get();
        try {
            if (!constructor.BindCustomDataVariable(name, {definition, definition}))
                throw std::runtime_error("Could not bind data map: " + name);
        } catch (...) {
            maps.erase(entry);
            throw;
        }
    }

    void replace_map(const std::string& name, DataMapDefinition::Members members) {
        const auto entry = maps.find(name);
        if (entry == maps.end()) throw std::runtime_error("Unknown data map: " + name);
        // Dirtying may allocate. Do it before the nonthrowing swap publishes the prepared snapshot.
        handle.DirtyVariable(name);
        entry->second->replace(members);
    }

    void bind_map_rows(const std::string& name, DataMapRowsDefinition::PendingRows rows, bool writable) {
        if (contains(name)) throw std::runtime_error("Data variable is already bound: " + name);
        auto entry = map_rows.emplace(name, std::make_unique<DataMapRowsDefinition>(std::move(rows), writable)).first;
        auto* definition = entry->second.get();
        try {
            if (!constructor.BindCustomDataVariable(name, {definition, definition}))
                throw std::runtime_error("Could not bind data map rows: " + name);
        } catch (...) {
            map_rows.erase(entry);
            throw;
        }
    }

    void replace_map_rows(const std::string& name, DataMapRowsDefinition::PendingRows rows) {
        const auto entry = map_rows.find(name);
        if (entry == map_rows.end()) throw std::runtime_error("Unknown data map rows: " + name);
        auto prepared = entry->second->prepare(rows);
        handle.DirtyVariable(name);
        entry->second->replace(prepared);
    }

    void publish_data_tree(const std::string& name, size_t source, size_t read, bool replace, bool writable = false,
                           size_t read_scalar = 0, size_t write_scalar = 0) {
        if (replace) {
            const auto existing = snapshots.find(name);
            if (existing == snapshots.end()) throw std::runtime_error("Unknown data tree snapshot: " + name);
            if (existing->second->is_live() != bool(read_scalar))
                throw std::invalid_argument("The data tree binding mode cannot change.");
            auto snapshot = DataSnapshotNode::read(source, read, existing->second->is_writable(), read_scalar, write_scalar);
            if (existing->second->Type() != snapshot->Type())
                throw std::invalid_argument("The data tree root kind cannot change.");
            // Dirtying may allocate. Keep the bound root address and publish by nonthrowing swap.
            handle.DirtyVariable(name);
            existing->second->replace_contents(*snapshot);
            return;
        }

        if (contains(name)) throw std::runtime_error("Data variable is already bound: " + name);
        const auto entry = snapshots.emplace(name, DataSnapshotNode::read(source, read, writable, read_scalar, write_scalar)).first;
        try {
            if (!constructor.BindCustomDataVariable(name, entry->second->variable()))
                throw std::runtime_error("Could not bind data tree snapshot: " + name);
        } catch (...) {
            snapshots.erase(entry);
            throw;
        }
    }

    void bind_dynamic_data_tree(const std::string& name, Rml::DataVariableType kind, int64_t token,
                                DynamicDataTreeNode::Access access) {
        if (contains(name)) throw std::runtime_error("Data variable is already bound: " + name);
        auto entry = dynamic_trees.emplace(name, std::make_unique<DynamicDataTreeNode>(kind, token, access)).first;
        try {
            if (!constructor.BindCustomDataVariable(name, entry->second->variable()))
                throw std::runtime_error("Could not bind dynamic data tree: " + name);
        } catch (...) {
            dynamic_trees.erase(entry);
            throw;
        }
    }

    void bind_list_map(const std::string& name, DataListMapDefinition& definition, DataListMapDefinition::Members members) {
        if (contains(name)) throw std::runtime_error("Data variable is already bound: " + name);
        definition.validate(members);
        auto slot = std::make_unique<DataListMapDefinition::Slot>(DataListMapDefinition::Slot{definition, std::move(members)});
        auto entry = list_maps.emplace(name, std::move(slot)).first;
        try {
            if (!constructor.BindCustomDataVariable(name, {&definition, entry->second.get()}))
                throw std::runtime_error("Could not bind data list map: " + name);
        } catch (...) {
            list_maps.erase(entry);
            throw;
        }
    }

    void replace_list_map(const std::string& name, DataListMapDefinition::Members members) {
        const auto entry = list_maps.find(name);
        if (entry == list_maps.end()) throw std::runtime_error("Unknown data list map: " + name);
        auto& slot = *entry->second;
        slot.definition.validate(members);
        // Dirtying may allocate. Publish only after it succeeds.
        handle.DirtyVariable(name);
        slot.members.swap(members);
    }

    void bind_int_constant(const std::string& name, int32_t value) {
        if (contains(name)) throw std::runtime_error("Data variable is already bound: " + name);
        auto entry = int_constants.emplace(name).first;
        try {
            if (!constructor.BindCustomDataVariable(name, Rml::MakeLiteralIntVariable(value)))
                throw std::runtime_error("Could not bind integer constant: " + name);
        } catch (...) {
            int_constants.erase(entry);
            throw;
        }
    }

    void bind_scalar(const std::string& name, RegisteredScalarDefinition& definition, int64_t token, bool writable,
                     Rml::UniquePtr<Rml::VariableDefinition> owned_definition = {}) {
        if (contains(name)) throw std::runtime_error("Data variable is already bound: " + name);
        auto slot = std::make_unique<RegisteredScalarSlot>(RegisteredScalarSlot{token, writable, std::move(owned_definition)});
        auto entry = registered_scalars.emplace(name, std::move(slot)).first;
        try {
            if (!constructor.BindCustomDataVariable(name, {&definition, entry->second.get()}))
                throw std::runtime_error("Could not bind registered scalar: " + name);
        } catch (...) {
            registered_scalars.erase(entry);
            throw;
        }
    }

    void tree_node(const Callbacks& cb, int64_t token, int type, int64_t secondary, int kind, bool writable) {
        Rml::UniquePtr<Rml::VariableDefinition> def;
        switch (type) {
        case 0: def = Rml::MakeUnique<Rml::StructDefinition>(); break;
        case 1: def = Rml::MakeUnique<TreeArray>(cb, token, secondary); break;
        case 2: def = Rml::MakeUnique<TreeScalar>(cb, token, kind, writable); break;
        default: throw std::invalid_argument("Invalid data tree definition.");
        }
        store_tree_node(token, std::move(def));
    }

    void store_tree_node(int64_t token, Rml::UniquePtr<Rml::VariableDefinition> def) {
        if (!pending_tree.emplace(token, std::move(def)).second)
            throw std::invalid_argument("Duplicate data tree definition.");
    }

    static void validate_tree_node(const Rml::VariableDefinition& node) {
        if (node.Type() == Rml::DataVariableType::Array && !static_cast<const TreeArray&>(node).has_item())
            throw std::invalid_argument("A data tree array must have an item definition.");
    }

    void tree_add(int64_t parent, int64_t child, const std::string& name) {
        if (parent == child) throw std::invalid_argument("A data tree node cannot contain itself.");
        auto& root = pending_tree.at(parent);
        auto node = pending_tree.extract(child);
        if (!node) throw std::invalid_argument("Missing data tree child.");
        validate_tree_node(*node.mapped());
        if (root->Type() == Rml::DataVariableType::Struct) {
            auto* structure = static_cast<Rml::StructDefinition*>(root.get());
            const auto names = structure->ReflectMemberNames();
            if (name.empty() || std::find(names.begin(), names.end(), name) != names.end())
                throw std::invalid_argument("Invalid or duplicate data tree member: " + name);
            structure->AddMember(name, std::move(node.mapped()));
        } else if (root->Type() == Rml::DataVariableType::Array) {
            static_cast<TreeArray*>(root.get())->set_item(std::move(node.mapped()));
        } else throw std::invalid_argument("A scalar cannot contain a data tree child.");
    }

    void tree_bind(const Callbacks& cb, int64_t token, int64_t definition, const std::string& name) {
        if (contains(name)) throw std::runtime_error("Data variable is already bound: " + name);
        auto root = pending_tree.extract(definition);
        if (!root || !pending_tree.empty()) throw std::runtime_error("Incomplete data tree definition.");
        validate_tree_node(*root.mapped());
        auto it = trees.emplace(name, std::make_unique<DataTree>(cb, token, std::move(root.mapped()))).first;
        try {
            if (!constructor.BindCustomDataVariable(name, it->second->variable()))
                throw std::runtime_error("Could not bind data tree: " + name);
        } catch (...) {
            trees.erase(it);
            throw;
        }
    }

    void row_begin(int64_t token) {
        if (!pending_rows.emplace(token, Rml::MakeUnique<Rml::StructDefinition>()).second)
            throw std::runtime_error("Data row definition is already pending.");
    }

    void row_member(const Callbacks& cb, int64_t token, const std::string& name, int kind, int64_t member, bool writable) {
        auto& row = pending_rows.at(token);
        const auto names = row->ReflectMemberNames();
        if (name.empty() || std::find(names.begin(), names.end(), name) != names.end())
            throw std::runtime_error("Invalid or duplicate data row member: " + name);
        row->AddMember(name, Rml::MakeUnique<IndexedValue>(cb, member, kind, writable));
    }

    void row_bind(const Callbacks& cb, int64_t token, const std::string& name) {
        auto row = pending_rows.extract(token);
        if (!row || row.mapped()->ReflectMemberNames().empty())
            throw std::runtime_error("A data row definition must have members.");
        bind_array(name, cb, token, std::move(row.mapped()));
    }

    void bind_array(const std::string& name, const Callbacks& callbacks, int64_t token, Rml::UniquePtr<Rml::VariableDefinition> item) {
        if (contains(name)) throw std::runtime_error("Data variable is already bound: " + name);
        auto it = arrays.emplace(name, std::make_unique<DataArray>(callbacks, token, std::move(item))).first;
        try {
            if (!constructor.BindCustomDataVariable(name, it->second->variable()))
                throw std::runtime_error("Could not bind data array: " + name);
        } catch (...) {
            arrays.erase(it);
            throw;
        }
    }

    DataValue& value(const std::string& name, int kind) {
        auto it = values.find(name);
        if (it == values.end()) throw std::runtime_error("Unknown data variable: " + name);
        if (it->second->kind != kind) throw std::runtime_error("Data variable has a different type: " + name);
        return *it->second;
    }

    void bind(const std::string& name, int kind, const std::string& text, double number, bool boolean,
              const Callbacks* callbacks = nullptr, int64_t token = 0, bool writable = true) {
        if (kind < 0 || kind > 2) throw std::runtime_error("Invalid data variable type.");
        if (contains(name)) throw std::runtime_error("Data variable is already bound: " + name);
        auto storage = std::make_unique<DataValue>();
        storage->kind = kind;
        storage->text = text;
        storage->number = number;
        storage->boolean = boolean;
        storage->callbacks = callbacks;
        storage->token = token;
        storage->writable = writable;
        auto* raw = storage.get();
        // Insert before registration so allocation failures cannot leave RmlUi with dangling callbacks.
        values.emplace(name, std::move(storage));
        bool bound = false;
        try {
            bound = constructor.BindCustomDataVariable(name, {&value_definition, raw});
        } catch (...) {
            values.erase(name);
            throw;
        }
        if (!bound) {
            values.erase(name);
            throw std::runtime_error("Could not bind data variable: " + name);
        }
    }

    DataValue& get(const std::string& name, int kind) {
        auto& v = value(name, kind);
        v.read();
        return v;
    }

    bool try_dirty_all() {
        for (auto& pair : arrays)
            if (!pair.second->try_refresh()) return false;
        for (auto& pair : trees)
            if (!pair.second->try_refresh()) return false;
        handle.DirtyAllVariables();
        return true;
    }

    void set(const std::string& name, int kind, const std::string& text, double number, bool boolean) {
        auto& v = value(name, kind);
        if (!v.writable) throw std::runtime_error("Data variable is read-only: " + name);
        switch (kind) {
        case 0: v.text = text; break;
        case 1: v.number = number; break;
        case 2: v.boolean = boolean; break;
        }
        if (v.write()) handle.DirtyVariable(name);
    }
};
} // namespace sharp
