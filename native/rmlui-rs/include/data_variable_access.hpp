#pragma once

#include "data_model.hpp"

namespace sharp {

using NamedDataVariableSetter = bool (*)(Rml::Context&, Rml::DataVariable&, const Rml::Variant&) noexcept;

inline void write_data_variable_kinds(const Rml::DataModelConstructor& constructor, size_t destination, size_t visitor) {
    using Visit = int (*)(size_t, const char*, int32_t);
    const auto visit = reinterpret_cast<Visit>(visitor);
    const auto& variables = Rml::Detail::DataModelConstructorAccessor::GetAllVariables(constructor);
    for (const auto& entry : variables) {
        if (!visit(destination, entry.first.c_str(), static_cast<int32_t>(entry.second.Type())))
            throw std::runtime_error("Could not return data variable kinds.");
    }
}

inline int64_t access_data_variable(const Rml::DataModelConstructor& constructor, Rml::DataModelHandle* writable,
                                    const Rml::String& root, int32_t operation,
                                    size_t transfer, size_t read, size_t write,
                                    NamedDataVariableSetter setter = nullptr, Rml::Context* context = nullptr) {
    using Append = int (*)(void*, const VariantData*) noexcept;
    using Read = int (*)(size_t, void*, Append);
    using Write = int (*)(size_t, const VariantData*);

    if (operation < 0 || operation > 3 || (operation == 3 ? !writable : !write) || !read || (setter && !context))
        throw std::invalid_argument("Invalid data variable access operation.");
    const auto& variables = Rml::Detail::DataModelConstructorAccessor::GetAllVariables(constructor);
    const auto found = variables.find(root);
    if (found == variables.end()) return 0;

    Rml::VariantList arguments;
    if (!reinterpret_cast<Read>(read)(transfer, &arguments, [](void* destination, const VariantData* wire) noexcept {
        try {
            Rml::Variant value;
            if (!VariantData::assign(&value, wire)) return 0;
            static_cast<Rml::VariantList*>(destination)->push_back(std::move(value));
            return 1;
        } catch (...) { return 0; }
    })) throw std::runtime_error("Could not read the data variable address or value.");
    if (operation == 3 && arguments.empty())
        throw std::invalid_argument("Missing data variable value.");

    // DataVariables may borrow backing collection addresses. Keep them within this call.
    auto variable = found->second;
    const size_t path_length = arguments.size() - (operation == 3 ? 1 : 0);
    for (size_t i = 0; i < path_length; ++i) {
        const auto& entry = arguments[i];
        switch (entry.GetType()) {
        case Rml::Variant::INT:
            if (variable.Type() != Rml::DataVariableType::Array) return 0;
            variable = variable.Child(entry.GetReference<int>());
            break;
        case Rml::Variant::STRING: {
            const auto& name = entry.GetReference<Rml::String>();
            if (variable.Type() != Rml::DataVariableType::Struct &&
                !(variable.Type() == Rml::DataVariableType::Array && name == "size")) return 0;
            variable = variable.Child(name);
            break;
        }
        default: throw std::invalid_argument("Invalid data variable path segment.");
        }
        if (!variable) return 0;
    }

    auto send = [=](const Rml::Variant& value) {
        const auto wire = VariantData::from(value, nullptr);
        if (!reinterpret_cast<Write>(write)(transfer, &wire))
            throw std::runtime_error("Could not return a data variable result.");
    };
    using Kind = Rml::DataVariableType;
    switch (operation) {
    case 0: {
        auto* definition = Rml::Detail::DataVariableAccessor::GetDefinition(variable);
        if (definition->Type() == Kind::Struct) {
            for (const auto& member : definition->ReflectMemberNames()) send(Rml::Variant(member));
        }
        return int64_t(definition->Type()) + 1;
    }
    case 1:
        return variable.Type() == Kind::Array ? int64_t(variable.Size()) + 1 : 0;
    case 2: {
        Rml::Variant value;
        if (variable.Type() != Kind::Scalar || !variable.Get(value)) return 0;
        send(value);
        return 1;
    }
    case 3:
        if (variable.Type() != Kind::Scalar) return 0;
        if (setter ? !setter(*context, variable, arguments.back()) : !variable.Set(arguments.back())) return 0;
        writable->DirtyVariable(root);
        return 1;
    }
    throw std::invalid_argument("Invalid data variable operation.");
}

} // namespace sharp
