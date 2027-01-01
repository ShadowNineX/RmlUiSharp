#pragma once

#include "element_instancer.hpp"
#include "element_style_view.hpp"
#include "textarea_import_inspector.hpp"
#include "variant_parsing.hpp"
#include <RmlUi/Core/ElementScroll.h>
#include <RmlUi/Core/ElementText.h>
#include <RmlUi/Core/Elements/ElementForm.h>
#include <RmlUi/Core/Elements/ElementFormControlInput.h>
#include <RmlUi/Core/Elements/ElementFormControlSelect.h>
#include <RmlUi/Core/Elements/ElementProgress.h>
#include <RmlUi/Core/Elements/ElementTabSet.h>
#include <RmlUi/Core/PropertyDictionary.h>
#include <RmlUi/Core/XMLParser.h>
#include <cmath>
#include <limits>
#include <optional>
#include <typeindex>
#include <utility>
#include <vector>

namespace sharp {

struct DomImportSelect {
    Rml::String value;
    int selected;
    int option_count;
};

enum class DomImportRoute { Dom, SelectOption, OptionLabel };

struct DomImportNode {
    Rml::String tag, instancer_name, classes;
    Rml::XMLAttributes attributes;
    Rml::PropertyDictionary inline_style;
    std::optional<Rml::String> text;
    std::optional<Rml::String> range_value;
    std::optional<Rml::String> editor_value;
    std::optional<DomImportSelect> select;
    std::type_index native_type;
    size_t parent;
    DomImportRoute route;
};

inline bool importable_value(const Rml::Variant& value) {
    return value.GetType() != Rml::Variant::VOIDPTR && value.GetType() != Rml::Variant::SCRIPTINTERFACE;
}

inline bool importable_option_markup_name(const Rml::String& name) {
    // The widget serializes labels into RML for its selected-value display.
    return !name.empty() && name.find_first_not_of("abcdefghijklmnopqrstuvwxyz0123456789_-") == Rml::String::npos;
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
    static const Rml::String default_type = "text";
    const auto* type = element.GetAttribute("type");
    if (!type) return &default_type;
    return type->GetType() == Rml::Variant::STRING ? &type->GetReference<Rml::String>() : nullptr;
}

inline bool is_dom_import_action_input(const Rml::String& type) {
    return type == "button" || type == "submit";
}

inline bool has_recreatable_dom_import_input_label(const Rml::ElementFormControlInput& input) {
    const auto value = input.GetValue();
    if (value.empty()) return input.GetNumChildren(true) == 0;
    if (input.GetNumChildren() != 1 || input.GetNumChildren(true) != 1) return false;
    auto* label = dynamic_cast<Rml::ElementText*>(input.GetChild(0));
    return label && typeid(*label) == typeid(Rml::ElementText) && label->GetTagName().empty() &&
        label->GetText() == value && label->GetNumChildren(true) == 0 && label->GetAttributes().empty() &&
        label->GetClassNames().empty() && label->GetActivePseudoClasses().empty() &&
        inline_style_dictionary(*label).GetProperties().empty();
}

inline void require_dom_import_input(const Rml::Element& element) {
    const auto* type = dom_import_input_type(element);
    if (!type || (*type != "checkbox" && *type != "range" && *type != "text" && !is_dom_import_action_input(*type)))
        throw std::invalid_argument("Import supports only native checkbox, range, plain-text, button and submit inputs.");
    if (element.HasAttribute("disabled") != element.IsPseudoClassSet("disabled"))
        throw std::invalid_argument("Import requires an input without disabled pseudo-class overrides.");

    if (is_dom_import_action_input(*type)) {
        if (!has_recreatable_dom_import_input_label(static_cast<const Rml::ElementFormControlInput&>(element)))
            throw std::invalid_argument("Import requires a button or submit input with only its default label.");
        return;
    }
    if (element.GetNumChildren() != 0)
        throw std::invalid_argument("Import requires a native input without authored DOM children.");
    if (*type == "checkbox" &&
        (element.GetNumChildren(true) != 0 || element.HasAttribute("checked") != element.IsPseudoClassSet("checked")))
        throw std::invalid_argument("Import requires a checkbox input without children or checked pseudo-class overrides.");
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

inline Rml::String snapshot_dom_import_text_input(Rml::ElementFormControlInput& input) {
    auto* context = input.GetContext();
    if (input.IsPseudoClassSet("focus") || (context && input.Contains(context->GetFocusElement())) ||
        input.GetScrollLeft() != 0.f || input.GetScrollTop() != 0.f)
        throw std::invalid_argument("Import requires an unfocused and unscrolled plain-text input.");
    auto value = Rml::SharpTextareaImportInspector::snapshot_plain_input(input);
    for (const auto& name : input.GetActivePseudoClasses())
        if (name != "disabled" && name != "placeholder-shown")
            throw std::invalid_argument("Import cannot restore active pseudo-classes on a plain-text input.");
    return value;
}

inline Rml::String snapshot_dom_import_textarea(Rml::ElementFormControlTextArea& textarea) {
    auto* context = textarea.GetContext();
    if (textarea.IsPseudoClassSet("focus") || (context && textarea.Contains(context->GetFocusElement())) ||
        textarea.GetScrollLeft() != 0.f || textarea.GetScrollTop() != 0.f)
        throw std::invalid_argument("Import requires an unfocused and unscrolled textarea.");
    int start = 0, end = 0;
    textarea.GetSelection(&start, &end, nullptr);
    if (start != 0 || end != 0 || Rml::SharpTextareaImportInspector::has_composition(textarea))
        throw std::invalid_argument("Import cannot restore textarea selection or composition state.");

    // The pinned widget installs two text nodes and a selection element before author children.
    // Recognize an optional native scrollbar by its identity, never by its tag alone.
    const int children = textarea.GetNumChildren(true);
    if (textarea.GetNumChildren() != 0 || children < 3 ||
        typeid(*textarea.GetChild(0)) != typeid(Rml::ElementText) ||
        typeid(*textarea.GetChild(1)) != typeid(Rml::ElementText) || textarea.GetChild(2)->GetTagName() != "selection")
        throw std::invalid_argument("Import requires a textarea without authored child elements.");
    auto& scroll = *textarea.GetElementScroll();
    for (int i = 3; i < children; ++i) {
        auto* child = textarea.GetChild(i);
        if (child != scroll.GetScrollbar(Rml::ElementScroll::VERTICAL) && child != scroll.GetScrollbar(Rml::ElementScroll::HORIZONTAL))
            throw std::invalid_argument("Import cannot restore extra non-DOM children in a textarea.");
    }

    auto value = textarea.GetValue();
    const bool shows_placeholder = value.empty() && !textarea.GetAttribute<Rml::String>("placeholder", "").empty();
    if (textarea.HasAttribute("disabled") != textarea.IsPseudoClassSet("disabled") ||
        shows_placeholder != textarea.IsPseudoClassSet("placeholder-shown"))
        throw std::invalid_argument("Import cannot restore a textarea's disabled or placeholder pseudo-class override.");
    for (const auto& name : textarea.GetActivePseudoClasses())
        if (name != "disabled" && name != "placeholder-shown")
            throw std::invalid_argument("Import cannot restore active pseudo-classes on a textarea.");
    return value;
}

inline DomImportSelect snapshot_dom_import_select(Rml::ElementFormControlSelect& select) {
    // GetNumOptions and GetOption call MoveChildren. Refuse unprocessed children
    // so the source is unchanged during snapshotting.
    if (select.GetNumChildren() != 0 || select.GetNumChildren(true) != 3 ||
        select.GetChild(2)->GetTagName() != "selectbox")
        throw std::invalid_argument("Import requires an initialized native select with no pending DOM options.");
    auto& box = *select.GetChild(2);
    auto* context = select.GetContext();
    if (select.IsSelectBoxVisible() || select.IsPseudoClassSet("focus") ||
        (context && select.Contains(context->GetFocusElement())) ||
        select.GetScrollLeft() != 0.f || select.GetScrollTop() != 0.f ||
        box.GetScrollLeft() != 0.f || box.GetScrollTop() != 0.f)
        throw std::invalid_argument("Import requires a closed, unfocused and unscrolled select.");
    if (select.HasAttribute("disabled") != select.IsPseudoClassSet("disabled"))
        throw std::invalid_argument("Import cannot restore a select's disabled pseudo-class override.");
    for (const auto& name : select.GetActivePseudoClasses())
        if (name != "disabled")
            throw std::invalid_argument("Import cannot restore active pseudo-classes on a select.");
    DomImportSelect state{select.GetValue(), select.GetSelection(), select.GetNumOptions()};
    if (state.selected < 0 && (state.option_count != 0 || !state.value.empty()))
        throw std::invalid_argument("Import cannot restore a select without a selected option unless it is empty.");
    if (state.selected >= 0) {
        const auto* option = select.GetOption(state.selected);
        if (!option || state.value != option->GetAttribute<Rml::String>("value", ""))
            throw std::invalid_argument("Import cannot restore a select whose value differs from its selected option.");
    }
    return state;
}

inline void require_dom_import_option_node(Rml::Element& element, DomImportRoute route) {
    const auto& tag = element.GetTagName();
    if (route == DomImportRoute::SelectOption) {
        if (typeid(element) != typeid(Rml::Element) || tag != "option" ||
            element.HasAttribute("selected") != element.IsPseudoClassSet("checked"))
            throw std::invalid_argument("Import requires native select options without checked pseudo-class overrides.");
    } else if (typeid(element) != typeid(Rml::ElementText)) {
        const auto markup_tag = Rml::StringUtilities::ToLower(tag);
        if (typeid(element) != typeid(Rml::Element) || !importable_option_markup_name(markup_tag) ||
            Rml::XMLParser::GetNodeHandler(markup_tag) ||
            Rml::Factory::GetElementInstancer(markup_tag) != Rml::Factory::GetElementInstancer("*"))
            throw std::invalid_argument("Import supports only plain markup and text in select option labels.");
    }

    for (const auto& name : element.GetActivePseudoClasses())
        if (route != DomImportRoute::SelectOption || name != "checked")
            throw std::invalid_argument("Import cannot restore active pseudo-classes inside a select option.");
    if (element.GetNumChildren() != element.GetNumChildren(true) ||
        element.GetScrollLeft() != 0.f || element.GetScrollTop() != 0.f)
        throw std::invalid_argument("Import cannot restore scrolled or non-DOM content in a select option.");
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
    if (typeid(element) == typeid(Rml::ElementFormControlSelect) && tag == "select")
        return tag;
    if (typeid(element) == typeid(Rml::ElementFormControlTextArea) && tag == "textarea")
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
    throw std::invalid_argument("Import supports plain elements, plain text, native forms, progress, selects, textareas, supported inputs, and registered managed elements.");
}

inline void require_dom_import_source(const Rml::Element& element) {
    for (auto* child = &element; auto* parent = child->GetParentNode(); child = parent) {
        for (int i = parent->GetNumChildren(); i < parent->GetNumChildren(true); ++i) {
            if (parent->GetChild(i) == child)
                throw std::invalid_argument("Import requires a source outside non-DOM children.");
        }
        if (dynamic_cast<Rml::ElementFormControlSelect*>(parent))
            throw std::invalid_argument("Import requires copying a select together with its options.");
        if (const auto* input_type = dom_import_input_type(*parent); input_type && is_dom_import_action_input(*input_type))
            throw std::invalid_argument("Import requires copying a button or submit input together with its label.");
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
        DomImportRoute route;
    };
    constexpr int max_depth = 256;
    std::vector<Pending> pending{{&root, 0, 0, DomImportRoute::Dom}};
    std::vector<DomImportNode> result;
    while (!pending.empty()) {
        const auto next = pending.back();
        pending.pop_back();
        auto& element = *next.element;
        if (next.depth >= max_depth)
            throw std::invalid_argument("Import supports subtrees up to 256 levels deep.");
        if (dynamic_cast<Rml::ElementDocument*>(&element) || element.GetDataModel())
            throw std::invalid_argument("Import requires a DOM subtree without a document node or attached data model.");
        if (next.route != DomImportRoute::Dom)
            require_dom_import_option_node(element, next.route);

        auto instancer = dom_import_instancer(element);
        if (const auto* managed = dynamic_cast<const ManagedElement*>(&element); managed && !managed->has_active_instancer())
            throw std::invalid_argument("Cannot import a managed element whose original instancer is no longer active.");
        const auto& attributes = element.GetAttributes();
        for (const auto& [name, value] : attributes) {
            if (next.route != DomImportRoute::Dom && !importable_option_markup_name(name))
                throw std::invalid_argument("Import cannot serialize an invalid select option attribute name.");
            if (!importable_value(value) || name == "data-model" ||
                Rml::Factory::GetStructuralDataViewAttributeNames().count(name) ||
                (next.route != DomImportRoute::Dom && name.compare(0, 5, "data-") == 0) ||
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
        const auto* input_type = dom_import_input_type(element);
        std::optional<Rml::String> range_value;
        std::optional<Rml::String> editor_value;
        if (input_type) {
            auto& input = static_cast<Rml::ElementFormControlInput&>(element);
            if (*input_type == "range") range_value = snapshot_dom_import_range(input);
            if (*input_type == "text") editor_value = snapshot_dom_import_text_input(input);
        }
        if (typeid(element) == typeid(Rml::ElementFormControlTextArea))
            editor_value = snapshot_dom_import_textarea(static_cast<Rml::ElementFormControlTextArea&>(element));
        auto* select = dynamic_cast<Rml::ElementFormControlSelect*>(&element);
        std::optional<DomImportSelect> select_state;
        if (select) select_state = snapshot_dom_import_select(*select);
        const size_t index = result.size();
        result.push_back({element.GetTagName(), std::move(instancer),
            element.GetClassNames(), attributes, properties, text ? std::optional<Rml::String>(text->GetText()) : std::nullopt,
            std::move(range_value), std::move(editor_value), std::move(select_state), typeid(element), next.parent, next.route});
        // The widget's value can diverge from the attribute, for example when min and max are equal.
        // Give the factory the live value in place of its original markup.
        if (const auto& live = result.back().range_value)
            result.back().attributes["value"] = *live;
        if (select) {
            const auto& state = *result.back().select;
            for (int i = state.option_count - 1; i >= 0; --i) {
                auto* option = select->GetOption(i);
                if (option->HasAttribute("selected") != (i == state.selected))
                    throw std::invalid_argument("Import cannot restore multiple selected options in one select.");
                pending.push_back({option, index, next.depth + 1, DomImportRoute::SelectOption});
            }
        } else if (!input_type || !is_dom_import_action_input(*input_type)) {
            // Button and submit labels are DOM children, but their instancers recreate them from value.
            const auto route = next.route == DomImportRoute::Dom ? DomImportRoute::Dom : DomImportRoute::OptionLabel;
            for (int i = element.GetNumChildren() - 1; i >= 0; --i)
                pending.push_back({element.GetChild(i), index, next.depth + 1, route});
        }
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
        if (const auto* input_type = dom_import_input_type(*copy); input_type && is_dom_import_action_input(*input_type) &&
            !has_recreatable_dom_import_input_label(static_cast<const Rml::ElementFormControlInput&>(*copy)))
            throw std::runtime_error("The factory could not recreate the imported input label.");
        if (entry.range_value && static_cast<const Rml::ElementFormControlInput&>(*copy).GetValue() != *entry.range_value)
            throw std::invalid_argument("The destination range input could not restore the live source value.");
        if (entry.editor_value) {
            if (auto* input = dynamic_cast<Rml::ElementFormControlInput*>(copy.get())) {
                if (snapshot_dom_import_text_input(*input) != *entry.editor_value)
                    throw std::invalid_argument("The destination plain-text input could not restore the live source value.");
            } else if (static_cast<const Rml::ElementFormControlTextArea&>(*copy).GetValue() != *entry.editor_value) {
                throw std::invalid_argument("The destination textarea could not restore the live source value.");
            }
        }
        if (entry.text) static_cast<Rml::ElementText&>(*copy).SetText(*entry.text);
        auto* pointer = copy.get();
        if (entry.route == DomImportRoute::SelectOption) {
            auto& select = static_cast<Rml::ElementFormControlSelect&>(*parent);
            const int index = select.Add(std::move(copy));
            if (index < 0 || select.GetOption(index) != pointer)
                throw std::runtime_error("Could not append an imported select option.");
            // Adding an option applies widget defaults for display and clip. Restore
            // the source's live inline declarations after those defaults are installed.
            restore_imported_inline_style(*pointer, entry.inline_style, entry.classes);
        } else {
            restore_imported_inline_style(*copy, entry.inline_style, entry.classes);
            if (parent) {
                if (parent->AppendChild(std::move(copy)) != pointer)
                    throw std::runtime_error("Could not append an imported child.");
            } else {
                root = std::move(copy);
            }
        }
        instances.push_back(pointer);
    }
    for (size_t i = 0; i < nodes.size(); ++i) {
        if (const auto& state = nodes[i].select) {
            auto& select = static_cast<Rml::ElementFormControlSelect&>(*instances[i]);
            if (state->selected >= 0 && select.GetSelection() != state->selected)
                select.SetSelection(state->selected);
            if (select.GetNumOptions() != state->option_count || select.GetSelection() != state->selected ||
                select.GetValue() != state->value)
                throw std::runtime_error("The destination select could not restore the live source selection.");
        }
    }
    return root;
}

} // namespace sharp
