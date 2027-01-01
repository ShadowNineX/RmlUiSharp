#pragma once

#include "data_model.hpp"
#include "data_variable_write.hpp"

namespace sharp {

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
                                    DataVariableWriter writer = nullptr, Rml::Context* context = nullptr,
                                    bool managed_root = false, DataVariableInspector inspector = nullptr,
                                    DataVariablePathWriter path_writer = nullptr,
                                    DataVariablePathMaterializer path_materializer = nullptr) {
    using Append = int (*)(void*, const VariantData*) noexcept;
    using Read = int (*)(size_t, void*, Append);
    using Write = int (*)(size_t, const VariantData*);

    constexpr int32_t materialize = 5;
    if (operation < 0 || operation > materialize || (operation == 3 && !writable) ||
        (operation != 3 && operation != materialize && !write) || !read ||
        ((writer || inspector || path_writer || path_materializer) && !context))
        throw std::invalid_argument("Invalid data variable access operation.");
    const auto& variables = Rml::Detail::DataModelConstructorAccessor::GetAllVariables(constructor);
    const auto found = variables.find(root);
    if (found == variables.end()) return 0;

    struct VariableArguments {
        Rml::VariantList values;
        bool invalid_text = false;
        bool invalid_path_text = false;
    } input;
    if (!reinterpret_cast<Read>(read)(transfer, &input, [](void* destination, const VariantData* wire) noexcept {
        try {
            Rml::Variant value;
            if (!VariantData::assign(&value, wire)) return 0;
            auto& args = *static_cast<VariableArguments*>(destination);
            args.invalid_path_text |= args.invalid_text;
            args.invalid_text = wire->type == Rml::Variant::STRING && wire->integer != 0;
            args.values.push_back(std::move(value));
            return 1;
        } catch (...) { return 0; }
    })) throw std::runtime_error("Could not read the data variable address or value.");
    const auto& arguments = input.values;
    if (operation == 3 && arguments.empty())
        throw std::invalid_argument("Missing data variable value.");

    // DataVariables may borrow backing collection addresses. Keep them within this call.
    auto variable = found->second;
    const size_t path_length = arguments.size() - (operation == 3 ? 1 : 0);
    if (operation == materialize) {
        if (!path_materializer || path_length == 0) return 0;
        if (input.invalid_path_text || input.invalid_text) return 2;
        return path_materializer(*context, variable, arguments.data(), path_length) == DataVariableInspectionResult::Inspected;
    }
    if (path_writer && operation == 3 && path_length != 0) {
        using Result = DataVariableWriteResult;
        const auto result = path_writer(*context, variable, arguments.data(), path_length,
            (input.invalid_path_text || input.invalid_text) ? nullptr : &arguments.back());
        if (result == Result::Written) {
            writable->DirtyVariable(root);
            return 1;
        }
        if (result != Result::Unrecognized) return result == Result::InvalidText ? 2 : 0;
    }
    // Managed writes must resolve the exact member names before calling a setter.
    if (operation == 3 && managed_root && input.invalid_path_text) return 0;

    auto send = [=](const Rml::Variant& value) {
        const auto wire = VariantData::from(value, nullptr);
        if (!reinterpret_cast<Write>(write)(transfer, &wire))
            throw std::runtime_error("Could not return a data variable result.");
    };
    if (inspector && (operation == 4 || (operation == 2 && path_length != 0))) {
        const auto inspection = operation == 4 ? DataVariableInspection::RawSequenceLength : DataVariableInspection::ScalarLeaf;
        Rml::Variant value;
        const auto result = inspector(*context, variable, arguments.data(), path_length, inspection, value);
        if (result == DataVariableInspectionResult::Inspected) {
            if (operation == 4) return int64_t(value.GetReference<int>()) + 1;
            send(value);
            return 1;
        }
        if (result == DataVariableInspectionResult::Rejected) return 0;
    }
    if (operation == 4) return 0;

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

    // A malformed path to an exact variant binding must not alias a valid replacement character.
    if (operation != 3 && (input.invalid_text || input.invalid_path_text) &&
        dynamic_cast<const TreeVariantScalar*>(Rml::Detail::DataVariableAccessor::GetDefinition(variable))) return 0;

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
    case 3: {
        if (variable.Type() != Kind::Scalar) return 0;
        const auto& value = arguments.back();
        using Result = DataVariableWriteResult;
        const auto result = writer ? writer(*context, variable, input.invalid_text ? nullptr : &value) : Result::Unrecognized;
        if (result == Result::InvalidText) return 2; // The managed caller reports an encoding failure.
        if (result == Result::Unrecognized) {
            if (!managed_root) return 0;
            // Exact variant bindings reject malformed UTF-16 before calling the setter.
            if (input.invalid_text) {
                const auto* definition = Rml::Detail::DataVariableAccessor::GetDefinition(variable);
                if (dynamic_cast<const TreeVariantScalar*>(definition) || dynamic_cast<const DataSnapshotNode*>(definition) ||
                    dynamic_cast<const DynamicDataTreeNode*>(definition)) return 0;
                const auto* registered = dynamic_cast<const RegisteredScalarDefinition*>(definition);
                if (input.invalid_text && registered && registered->is_variant_function()) return 0;
            }
            if (!variable.Set(value)) return 0;
        } else if (result != Result::Written) {
            return 0;
        }
        writable->DirtyVariable(root);
        return 1;
    }
    }
    throw std::invalid_argument("Invalid data variable operation.");
}

} // namespace sharp
