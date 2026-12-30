#pragma once

#include "element_instancer.hpp"
#include "element_style_view.hpp"
#include "variant_parsing.hpp"
#include <RmlUi/Core/ElementText.h>
#include <RmlUi/Core/Elements/ElementForm.h>
#include <RmlUi/Core/Elements/ElementFormControlInput.h>
#include <RmlUi/Core/Elements/ElementProgress.h>
#include <RmlUi/Core/Elements/ElementTabSet.h>
#include <RmlUi/Core/PropertyDictionary.h>
#include <cmath>
#include <limits>
#include <optional>
#include <typeindex>
#include <utility>
#include <vector>

namespace sharp {

struct DomImportNode {
    Rml::String tag, instancer_name, classes;
    Rml::XMLAttributes attributes;
    Rml::PropertyDictionary inline_style;
    std::optional<Rml::String> text;
    std::optional<Rml::String> range_value;
    std::type_index native_type;
    size_t parent;
};

inline bool importable_value(const Rml::Variant& value) {
    return value.GetType() != Rml::Variant::VOIDPTR && value.GetType() != Rml::Variant::SCRIPTINTERFACE;
}

inline bool importable_control_number(const Rml::Variant& value) {
    switch (value.GetType()) {
    case Rml::Variant::STRING: {
        float parsed;
        return parse_variant_number(value.GetReference<Rml::String>(), parsed);
    }
    case Rml::Variant::FLOAT:
        return std::isfinite(value.GetReference<float>());
    case Rml::Variant::DOUBLE:
        return std::abs(value.GetReference<double>()) <= (std::numeric_limits<float>::max)();
    default:
        return true;
    }
}

inline const Rml::String* dom_import_input_type(const Rml::Element& element) {
    if (typeid(element) != typeid(Rml::ElementFormControlInput) || element.GetTagName() != "input")
        return nullptr;
    const auto* type = element.GetAttribute("type");
    return type && type->GetType() == Rml::Variant::STRING ? &type->GetReference<Rml::String>() : nullptr;
}

inline void require_dom_import_input(const Rml::Element& element) {
    const auto* type = dom_import_input_type(element);
    if (!type || (*type != "checkbox" && *type != "range"))
        throw std::invalid_argument("Import supports only native checkbox and range inputs.");
    if (element.HasAttribute("disabled") != element.IsPseudoClassSet("disabled"))
        throw std::invalid_argument("Import requires a checkbox or range input without disabled pseudo-class overrides.");

    if (*type == "range") {
        if (element.GetNumChildren() != 0)
            throw std::invalid_argument("Import requires a range input without DOM children.");
    } else if (element.GetNumChildren(true) != 0 || element.HasAttribute("checked") != element.IsPseudoClassSet("checked")) {
        throw std::invalid_argument("Import requires a checkbox input without children or checked pseudo-class overrides.");
    }
}

inline Rml::String snapshot_dom_import_range(const Rml::ElementFormControlInput& input) {
    for (const char* name : {"min", "max", "step"})
        if (const auto* attribute = input.GetAttribute(name); attribute && !importable_control_number(*attribute))
            throw std::invalid_argument("Import requires finite min, max and step attributes on a range input.");
    const float minimum = input.GetAttribute<float>("min", 0.f);
    const float maximum = input.GetAttribute<float>("max", 100.f);
    const float step = input.GetAttribute<float>("step", 1.f);
    auto value = input.GetValue();
    float numeric_value;
    if (step <= 0.f || !std::isfinite(maximum - minimum) || !parse_variant_number(value, numeric_value) ||
        !std::isfinite((numeric_value - minimum) / step))
        throw std::invalid_argument("The live range input value cannot be imported with its min, max and step.");
    return value;
}

inline Rml::String dom_import_instancer(const Rml::Element& element) {
    if (const auto* managed = dynamic_cast<const ManagedElement*>(&element))
        return managed->get_instancer_name();
    const auto& tag = element.GetTagName();
    // The wildcard is the ordinary Element instancer even when the element's tag has its own registered factory.
    if (typeid(element) == typeid(Rml::Element) && !tag.empty())
        return "*";
    if (typeid(element) == typeid(Rml::ElementText) && tag == "#text")
        return "#text";
    // The form constructor adds no widget children. Submission reads the current DOM descendants.
    if (typeid(element) == typeid(Rml::ElementForm) && tag == "form")
        return tag;
    // The progress factory creates its own non-DOM fill. Its value, maximum
    // and direction are reconstructed from the original attributes.
    if (typeid(element) == typeid(Rml::ElementProgress) && (tag == "progress" || tag == "progressbar"))
        return tag;
    if (dynamic_cast<const Rml::ElementTabSet*>(&element))
        throw std::invalid_argument("Cannot import a native tabset with factory-generated containers.");
    if (dynamic_cast<const Rml::ElementFormControlInput*>(&element)) {
        require_dom_import_input(element);
        return tag;
    }
    throw std::invalid_argument("Import supports plain elements, plain text, native forms, progress, checkbox and range inputs, and registered managed elements.");
}

inline void require_dom_import_source(const Rml::Element& element) {
    for (auto* child = &element; auto* parent = child->GetParentNode(); child = parent) {
        for (int i = parent->GetNumChildren(); i < parent->GetNumChildren(true); ++i) {
            if (parent->GetChild(i) == child)
                throw std::invalid_argument("Import requires a source outside non-DOM children.");
        }
        // A nested document can sit under a non-DOM child or native control of another document.
        // Exempt its type from classification and keep checking the edges above it.
        if (!dynamic_cast<const Rml::ElementDocument*>(parent))
            dom_import_instancer(*parent);
    }
}

inline std::vector<DomImportNode> snapshot_dom_import(Rml::Element& root) {
    require_dom_import_source(root);
    struct Pending {
        Rml::Element* element;
        size_t parent;
        int depth;
    };
    constexpr int max_depth = 256;
    std::vector<Pending> pending{{&root, 0, 0}};
    std::vector<DomImportNode> result;
    while (!pending.empty()) {
        const auto next = pending.back();
        pending.pop_back();
        auto& element = *next.element;
        if (next.depth >= max_depth)
            throw std::invalid_argument("Import supports subtrees up to 256 levels deep.");
        if (dynamic_cast<Rml::ElementDocument*>(&element) || element.GetDataModel())
            throw std::invalid_argument("Import requires a DOM subtree without a document node or attached data model.");

        auto instancer = dom_import_instancer(element);
        if (const auto* managed = dynamic_cast<const ManagedElement*>(&element); managed && !managed->has_active_instancer())
            throw std::invalid_argument("Cannot import a managed element whose original instancer is no longer active.");
        const auto& attributes = element.GetAttributes();
        for (const auto& [name, value] : attributes) {
            if (!importable_value(value) || name == "data-model" ||
                Rml::Factory::GetStructuralDataViewAttributeNames().count(name) ||
                (name.size() > 2 && name[0] == 'o' && name[1] == 'n' && value.GetType() == Rml::Variant::STRING))
                throw std::invalid_argument("Cannot import a runtime pointer, inline event, or data-model declaration.");
            if (typeid(element) == typeid(Rml::ElementProgress) && (name == "value" || name == "max") &&
                !importable_control_number(value))
                throw std::invalid_argument("Cannot import a progress element with a nonfinite or out-of-range value or max.");
        }

        const auto& properties = inline_style_dictionary(element);
        for (const auto& entry : properties.GetProperties())
            if (!importable_value(entry.second.value))
                throw std::invalid_argument("Cannot import a runtime pointer in inline style.");

        const auto* text = dynamic_cast<const Rml::ElementText*>(&element);
        std::optional<Rml::String> range_value;
        if (const auto* type = dom_import_input_type(element); type && *type == "range")
            range_value = snapshot_dom_import_range(static_cast<const Rml::ElementFormControlInput&>(element));
        const size_t index = result.size();
        result.push_back({element.GetTagName(), std::move(instancer),
            element.GetClassNames(), attributes, properties, text ? std::optional<Rml::String>(text->GetText()) : std::nullopt,
            std::move(range_value), typeid(element), next.parent});
        // The widget's value can diverge from the attribute, for example when min and max are equal.
        // Give the factory the live value in place of its original markup.
        if (const auto& live = result.back().range_value)
            result.back().attributes["value"] = *live;
        for (int i = element.GetNumChildren() - 1; i >= 0; --i)
            pending.push_back({element.GetChild(i), index, next.depth + 1});
    }
    return result;
}

inline Rml::ElementPtr instance_dom_import(const std::vector<DomImportNode>& nodes) {
    Rml::ElementPtr root;
    std::vector<Rml::Element*> instances;
    instances.reserve(nodes.size());
    for (const auto& entry : nodes) {
        auto* parent = instances.empty() ? nullptr : instances[entry.parent];
        auto copy = Rml::Factory::InstanceElement(parent, entry.instancer_name, entry.tag, entry.attributes);
        if (!copy || std::type_index(typeid(*copy)) != entry.native_type)
            throw std::runtime_error("The factory could not recreate the imported element's native type.");
        if (entry.range_value && static_cast<const Rml::ElementFormControlInput&>(*copy).GetValue() != *entry.range_value)
            throw std::invalid_argument("The destination range input could not restore the live source value.");
        if (entry.text) static_cast<Rml::ElementText&>(*copy).SetText(*entry.text);
        restore_imported_inline_style(*copy, entry.inline_style, entry.classes);
        auto* pointer = copy.get();
        if (parent) {
            if (parent->AppendChild(std::move(copy)) != pointer)
                throw std::runtime_error("Could not append an imported child.");
        } else {
            root = std::move(copy);
        }
        instances.push_back(pointer);
    }
    return root;
}

} // namespace sharp
