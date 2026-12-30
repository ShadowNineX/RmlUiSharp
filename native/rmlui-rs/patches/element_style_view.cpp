#include "element_style_view.hpp"
#include "ElementStyle.h"
#include "text_attribute_style.hpp"
#include <RmlUi/Core/ComputedValues.h>
#include <RmlUi/Core/PropertyDefinition.h>
#include <RmlUi/Core/StyleSheet.h>
#include <RmlUi/Core/StyleSheetSpecification.h>
#include <stdexcept>
#include <type_traits>
#include <utility>

namespace sharp {

const Rml::Property* specified_property(Rml::Element& element, Rml::PropertyId id) {
    return element.GetStyle()->GetSpecifiedProperty(id);
}

const Rml::Property* specified_custom_property(Rml::Element& element, const Rml::String& name) {
    return element.GetStyle()->GetSpecifiedCustomProperty(name);
}

const Rml::Property* specified_shorthand(Rml::Element& element, Rml::ShorthandId id) {
    return element.GetStyle()->GetSpecifiedShorthand(id);
}

const Rml::Property* resolved_local_property(Rml::Element& element, Rml::PropertyId id) {
    return element.GetStyle()->GetLocalPropertyWithResolvedVariables(id);
}

bool resolve_keyframe_property(Rml::Element& element, const Rml::String& name, size_t index,
    Rml::PropertyId id, Rml::Property& result) {
    const auto* sheet = element.GetStyleSheet();
    const auto* keyframes = sheet ? sheet->GetKeyframes(name) : nullptr;
    if (!keyframes || index >= keyframes->blocks.size()) return false;

    const auto& declarations = keyframes->blocks[index].properties;
    std::optional<Rml::PropertyDictionary> substituted_shorthands;
    Rml::SmallUnorderedSet<Rml::String> variable_dependencies;
    const auto* property = element.GetStyle()->ResolveKeyFrameProperty(id, declarations.GetProperty(id),
        declarations, substituted_shorthands, variable_dependencies, result);
    if (!property) return false;
    if (property != &result) result = *property;
    return true;
}

const Rml::PropertyDictionary& inline_style_dictionary(Rml::Element& element) {
    return element.GetStyle()->GetLocalStyleProperties();
}

static void update_inline_style_dictionary(Rml::Element& element, const Rml::PropertyDictionary& properties, bool replace) {
    if (!replace && properties.Empty()) return;

    Rml::PropertyIdSet supported_placeholders;
    for (const auto& [id, value] : properties.GetVarShorthands()) {
        if (!Rml::StyleSheetSpecification::GetShorthand(id) || value.unit != Rml::Unit::VAR_EXPRESSION ||
            value.value.GetType() != Rml::Variant::STRING)
            throw std::invalid_argument("Style dictionary contains an invalid pending shorthand.");
        supported_placeholders |= Rml::StyleSheetSpecification::GetShorthandUnderlyingProperties(id);
    }

    auto& style = *element.GetStyle();
    // The pinned setters only mutate the inline dictionary and its corresponding dirty sets.
    // Stage both together so a failed copy or validation cannot change the live element.
    auto staged = style;
    if (replace) {
        const auto& original = style.GetLocalStyleProperties();
        for (const auto& [id, _] : original.GetProperties())
            if (!properties.GetProperty(id)) staged.RemoveProperty(id);
        for (const auto& [name, _] : original.GetCustomProperties())
            if (!properties.GetCustomProperty(name)) staged.RemoveCustomProperty(name);
        for (const auto& [id, _] : original.GetVarShorthands())
            if (!properties.GetVarShorthand(id)) staged.RemoveVarShorthand(id);
    }

    for (const auto& [id, value] : properties.GetProperties()) {
        if (value.unit == Rml::Unit::SHORTHAND_PLACEHOLDER && !supported_placeholders.Contains(id))
            throw std::invalid_argument("Style dictionary contains an orphaned shorthand placeholder.");
        if (!set_authored_inline_property(staged, id, value))
            throw std::invalid_argument("Style dictionary contains an unregistered inline property.");
    }
    for (const auto& [name, value] : properties.GetCustomProperties()) {
        if (name.compare(0, 2, "--") != 0 || (value.unit != Rml::Unit::STRING && value.unit != Rml::Unit::VAR_EXPRESSION) ||
            value.value.GetType() != Rml::Variant::STRING)
            throw std::invalid_argument("Style dictionary contains an invalid custom property.");
        staged.SetCustomProperty(name, value);
    }
    for (const auto& [id, value] : properties.GetVarShorthands())
        staged.SetVarShorthand(id, value);

    static_assert(std::is_nothrow_move_assignable_v<Rml::ElementStyle>);
    style = std::move(staged);
}

void apply_inline_style_dictionary(Rml::Element& element, const Rml::PropertyDictionary& properties) {
    update_inline_style_dictionary(element, properties, false);
}

void replace_inline_style_dictionary(Rml::Element& element, const Rml::PropertyDictionary& properties) {
    update_inline_style_dictionary(element, properties, true);
}

void restore_imported_inline_style(Rml::Element& element, const Rml::PropertyDictionary& properties,
    const Rml::String& classes) {
    auto& style = *element.GetStyle();
    // Factory applied the raw attributes. The live inline values can differ from their spelling.
    const auto initial = style.GetLocalStyleProperties();
    for (const auto& entry : initial.GetProperties())
        if (!properties.GetProperty(entry.first)) style.RemoveProperty(entry.first);
    for (const auto& entry : initial.GetCustomProperties())
        if (!properties.GetCustomProperty(entry.first)) style.RemoveCustomProperty(entry.first);
    for (const auto& entry : initial.GetVarShorthands())
        if (!properties.GetVarShorthand(entry.first)) style.RemoveVarShorthand(entry.first);

    for (const auto& [id, value] : properties.GetProperties())
        if (!style.SetProperty(id, value)) throw std::runtime_error("Could not import an inline property.");
    for (const auto& [name, value] : properties.GetCustomProperties())
        style.SetCustomProperty(name, value);
    for (const auto& [id, value] : properties.GetVarShorthands())
        style.SetVarShorthand(id, value);
    style.SetClassNames(classes);
}

bool any_style_properties_dirty(Rml::Element& element) {
    return element.GetStyle()->AnyPropertiesDirty();
}

void dirty_adopted_effects(Rml::Element& element) noexcept {
    auto& style = *element.GetStyle();
    const auto& computed = element.GetComputedValues();
    if (computed.has_decorator()) style.DirtyProperty(Rml::PropertyId::Decorator);
    if (computed.has_mask_image()) style.DirtyProperty(Rml::PropertyId::MaskImage);
    if (computed.has_filter()) style.DirtyProperty(Rml::PropertyId::Filter);
    if (computed.has_backdrop_filter()) style.DirtyProperty(Rml::PropertyId::BackdropFilter);
}

float resolve_relative_length(Rml::Element& element, Rml::NumericValue value, Rml::RelativeTarget target) {
    return element.GetStyle()->ResolveRelativeLength(value, target);
}

} // namespace sharp
