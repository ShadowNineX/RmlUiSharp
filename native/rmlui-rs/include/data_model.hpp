#pragma once

#include "services.hpp"
#include <RmlUi/Core/DataModelHandle.h>
#include <RmlUi/Core/Variant.h>
#include <memory>
#include <stdexcept>
#include <string>
#include <unordered_map>

namespace sharp {

struct DataValue {
    int kind;
    Rml::String text;
    double number = 0;
    bool boolean = false;
    const Callbacks* callbacks = nullptr;
    int64_t token = 0;
    bool writable = true;

    void read() {
        if (!callbacks) return;
        Rml::String next;
        int flag = 0;
        if (callbacks->read_property(token, &next, append_bytes, &number, &flag)) {
            text = std::move(next);
            boolean = flag != 0;
        }
    }

    void write() {
        if (callbacks)
            callbacks->write_property(token, text.c_str(), number, boolean);
    }
};

struct DataModel {
    std::string context_name;
    std::string model_name;
    Rml::DataModelConstructor constructor;
    Rml::DataModelHandle handle;
    std::unordered_map<std::string, std::unique_ptr<DataValue>> values;

    DataModel(std::string context, std::string name, Rml::DataModelConstructor model)
        : context_name(std::move(context)), model_name(std::move(name)), constructor(model), handle(model.GetModelHandle()) {}

    DataValue& value(const std::string& name, int kind) {
        auto it = values.find(name);
        if (it == values.end()) throw std::runtime_error("Unknown data variable: " + name);
        if (it->second->kind != kind) throw std::runtime_error("Data variable has a different type: " + name);
        return *it->second;
    }

    void bind(const std::string& name, int kind, const std::string& text, double number, bool boolean,
              const Callbacks* callbacks = nullptr, int64_t token = 0, bool writable = true) {
        if (kind < 0 || kind > 2) throw std::runtime_error("Invalid data variable type.");
        if (values.find(name) != values.end()) throw std::runtime_error("Data variable is already bound: " + name);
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
            if (writable) {
                setter = [raw](const Rml::Variant& input) {
                    switch (raw->kind) {
                    case 0: if (!input.GetInto(raw->text)) return; break;
                    case 1: if (!input.GetInto(raw->number)) return; break;
                    case 2: if (!input.GetInto(raw->boolean)) return; break;
                    }
                    raw->write();
                };
            }
            bound = constructor.BindFunc(name,
                [raw](Rml::Variant& result) {
                    raw->read();
                    switch (raw->kind) {
                    case 0: result = raw->text; break;
                    case 1: result = raw->number; break;
                    case 2: result = raw->boolean; break;
                    }
                },
                std::move(setter));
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
