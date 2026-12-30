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
    std::type_index native_type;
    size_t parent;
};

inline bool importable_value(const Rml::Variant& value) {
    return value.GetType() != Rml::Variant::VOIDPTR && value.GetType() != Rml::Variant::SCRIPTINTERFACE;
}

inline bool importable_progress_number(const Rml::Variant& value) {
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
        const auto* type = element.GetAttribute("type");
        if (typeid(element) != typeid(Rml::ElementFormControlInput) || tag != "input" || !type ||
            type->GetType() != Rml::Variant::STRING || type->GetReference<Rml::String>() != "checkbox")
            throw std::invalid_argument("Import supports only native checkbox inputs.");
        // The checkbox owns no widget children. Reject children left over from another
        // input type and state overrides that the checkbox factory cannot reconstruct.
        if (element.GetNumChildren(true) != 0 ||
            element.HasAttribute("checked") != element.IsPseudoClassSet("checked") ||
            element.HasAttribute("disabled") != element.IsPseudoClassSet("disabled"))
            throw std::invalid_argument("Import requires a checkbox input without children or checked/disabled pseudo-class overrides.");
        return tag;
    }
    throw std::invalid_argument("Import supports plain elements, plain text, native forms, progress and checkbox inputs, and registered managed elements.");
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
                !importable_progress_number(value))
                throw std::invalid_argument("Cannot import a progress element with a nonfinite or out-of-range value or max.");
        }

        const auto& properties = inline_style_dictionary(element);
        for (const auto& entry : properties.GetProperties())
            if (!importable_value(entry.second.value))
                throw std::invalid_argument("Cannot import a runtime pointer in inline style.");

        const auto* text = dynamic_cast<const Rml::ElementText*>(&element);
        const size_t index = result.size();
        result.push_back({element.GetTagName(), std::move(instancer),
            element.GetClassNames(), attributes, properties, text ? std::optional<Rml::String>(text->GetText()) : std::nullopt,
            typeid(element), next.parent});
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
