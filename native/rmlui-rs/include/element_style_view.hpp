#pragma once

#include <RmlUi/Core/Element.h>
#include <RmlUi/Core/PropertyDefinition.h>

namespace sharp {

RMLUICORE_API const Rml::Property* specified_property(Rml::Element& element, Rml::PropertyId id);
RMLUICORE_API const Rml::Property* specified_custom_property(Rml::Element& element, const Rml::String& name);
RMLUICORE_API const Rml::Property* specified_shorthand(Rml::Element& element, Rml::ShorthandId id);
RMLUICORE_API const Rml::Property* resolved_local_property(Rml::Element& element, Rml::PropertyId id);
RMLUICORE_API bool resolve_keyframe_property(Rml::Element& element, const Rml::String& name, size_t index,
    Rml::PropertyId id, Rml::Property& result);
RMLUICORE_API const Rml::PropertyDictionary& inline_style_dictionary(Rml::Element& element);
RMLUICORE_API void apply_inline_style_dictionary(Rml::Element& element, const Rml::PropertyDictionary& properties);
RMLUICORE_API void replace_inline_style_dictionary(Rml::Element& element, const Rml::PropertyDictionary& properties);
RMLUICORE_API void restore_imported_inline_style(Rml::Element& element, const Rml::PropertyDictionary& properties,
    const Rml::String& classes);
RMLUICORE_API bool any_style_properties_dirty(Rml::Element& element);
RMLUICORE_API void dirty_adopted_effects(Rml::Element& element) noexcept;
RMLUICORE_API float resolve_relative_length(Rml::Element& element, Rml::NumericValue value, Rml::RelativeTarget target);

} // namespace sharp
