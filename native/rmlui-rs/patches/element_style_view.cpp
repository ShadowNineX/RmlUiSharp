#include "element_style_view.hpp"
#include "ElementStyle.h"
#include <RmlUi/Core/PropertyDefinition.h>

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

bool any_style_properties_dirty(Rml::Element& element) {
    return element.GetStyle()->AnyPropertiesDirty();
}

float resolve_relative_length(Rml::Element& element, Rml::NumericValue value, Rml::RelativeTarget target) {
    return element.GetStyle()->ResolveRelativeLength(value, target);
}

} // namespace sharp
