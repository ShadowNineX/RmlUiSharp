#pragma once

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

    void bind(const std::string& name, int kind, const std::string& text, double number, bool boolean) {
        if (kind < 0 || kind > 2) throw std::runtime_error("Invalid data variable type.");
        if (values.find(name) != values.end()) throw std::runtime_error("Data variable is already bound: " + name);
        auto storage = std::make_unique<DataValue>();
        storage->kind = kind;
        storage->text = text;
        storage->number = number;
        storage->boolean = boolean;
        auto* raw = storage.get();
        // Insert before registration so allocation failures cannot leave RmlUi with dangling callbacks.
        values.emplace(name, std::move(storage));
        bool bound = false;
        try {
            bound = constructor.BindFunc(name,
                [raw](Rml::Variant& result) {
                    switch (raw->kind) {
                    case 0: result = raw->text; break;
                    case 1: result = raw->number; break;
                    case 2: result = raw->boolean; break;
                    }
                },
                [raw](const Rml::Variant& input) {
                    switch (raw->kind) {
                    case 0: input.GetInto(raw->text); break;
                    case 1: input.GetInto(raw->number); break;
                    case 2: input.GetInto(raw->boolean); break;
                    }
                });
        } catch (...) {
            values.erase(name);
            throw;
        }
        if (!bound) {
            values.erase(name);
            throw std::runtime_error("Could not bind data variable: " + name);
        }
    }

    void set(const std::string& name, int kind, const std::string& text, double number, bool boolean) {
        auto& v = value(name, kind);
        switch (kind) {
        case 0: v.text = text; break;
        case 1: v.number = number; break;
        case 2: v.boolean = boolean; break;
        }
        handle.DirtyVariable(name);
    }
};
} // namespace sharp
