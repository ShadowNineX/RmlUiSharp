#include "element_style_view.hpp"
#include "ElementStyle.h"
#include <RmlUi/Core/PropertyDefinition.h>
#include <stdexcept>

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

const Rml::PropertyDictionary& inline_style_dictionary(Rml::Element& element) {
    return element.GetStyle()->GetLocalStyleProperties();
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

float resolve_relative_length(Rml::Element& element, Rml::NumericValue value, Rml::RelativeTarget target) {
    return element.GetStyle()->ResolveRelativeLength(value, target);
}

} // namespace sharp
