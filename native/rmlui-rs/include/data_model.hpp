#pragma once

#include "services.hpp"
#include <RmlUi/Core/DataModelHandle.h>
#include <RmlUi/Core/Variant.h>
#include <memory>
#include <numeric>
#include <stdexcept>
#include <string>
#include <unordered_map>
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
        case 1: if (!input.GetInto(number)) return false; break;
        case 2: if (!input.GetInto(boolean)) return false; break;
        }
        return write(index);
    }
};

// RmlUi's ArrayDefinition handles address resolution, bounds and the 'size' member.
// Only indices live here. RmlUi reads and writes the actual values in the managed collection.
class DataArray final : public Rml::VariableDefinition {
    DataValue item;
    std::vector<int> indices;
    Rml::ArrayDefinition<std::vector<int>> array{this};
public:
    DataArray(const Callbacks& callbacks, int64_t token, int kind)
        : VariableDefinition(Rml::DataVariableType::Scalar), item{kind, {}, 0, false, &callbacks, token} {
        refresh();
    }
    Rml::DataVariable variable() { return {&array, &indices}; }
    void refresh() {
        const int count = item.callbacks->list_size(item.token);
        if (count < 0) throw std::runtime_error("Could not read the bound collection.");
        const size_t previous = indices.size();
        indices.resize(size_t(count));
        if (indices.size() > previous)
            std::iota(indices.begin() + previous, indices.end(), int(previous));
    }
    bool Get(void* ptr, Rml::Variant& result) override { return item.get(result, *static_cast<int*>(ptr)); }
    bool Set(void* ptr, const Rml::Variant& input) override { return item.set(input, *static_cast<int*>(ptr)); }
};

struct DataModel {
    std::string context_name;
    std::string model_name;
    Rml::DataModelConstructor constructor;
    Rml::DataModelHandle handle;
    std::unordered_map<std::string, std::unique_ptr<DataValue>> values;
    std::unordered_map<std::string, std::unique_ptr<DataArray>> arrays;

    DataModel(std::string context, std::string name, Rml::DataModelConstructor model)
        : context_name(std::move(context)), model_name(std::move(name)), constructor(model), handle(model.GetModelHandle()) {}

    bool contains(const std::string& name) const { return values.count(name) || arrays.count(name); }

    void bind_array(const std::string& name, int kind, const Callbacks& callbacks, int64_t token) {
        if (kind < 0 || kind > 2) throw std::runtime_error("Invalid array element type.");
        if (contains(name)) throw std::runtime_error("Data variable is already bound: " + name);
        auto it = arrays.emplace(name, std::make_unique<DataArray>(callbacks, token, kind)).first;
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
            Rml::DataSetFunc setter;
            if (writable) setter = [raw](const Rml::Variant& input) { raw->set(input); };
            bound = constructor.BindFunc(name, [raw](Rml::Variant& result) { raw->get(result); }, std::move(setter));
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

    void set(const std::string& name, int kind, const std::string& text, double number, bool boolean) {
        auto& v = value(name, kind);
        if (!v.writable) throw std::runtime_error("Data variable is read-only: " + name);
        switch (kind) {
        case 0: v.text = text; break;
        case 1: v.number = number; break;
        case 2: v.boolean = boolean; break;
        }
        v.write();
        handle.DirtyVariable(name);
    }
};
} // namespace sharp
