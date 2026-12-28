#pragma once

#include <RmlUi/Core/Decorator.h>
#include <RmlUi/Core/ElementDocument.h>
#include <RmlUi/Core/PropertyDefinition.h>
#include <RmlUi/Core/StyleSheet.h>
#include <RmlUi/Core/StyleSheetTypes.h>
#include <cstdint>
#include <stdexcept>

namespace sharp {

inline std::int64_t instance_element_decorators(Rml::Element& element, const Rml::Property& property) {
    if (!property.definition || property.unit != Rml::Unit::DECORATOR ||
        (property.definition->GetId() != Rml::PropertyId::Decorator && property.definition->GetId() != Rml::PropertyId::MaskImage))
        throw std::invalid_argument("Expected a parsed decorator or mask-image declaration.");

    // Use the owning sheet and manager together, just as ElementEffects does.
    // Native decorator instances can retain resources associated with that manager.
    const auto* document = element.GetOwnerDocument();
    const auto* sheet = element.GetStyleSheet();
    auto* manager = element.GetRenderManager();
    if (!document || !sheet || !manager)
        throw std::runtime_error("Decorator instancing requires an element with a compiled stylesheet and render manager.");

    const auto declarations = property.Get<Rml::DecoratorsPtr>();
    if (!declarations) return 0;
    const Rml::PropertySource document_source(document->GetSourceURL(), 0, "");
    const auto* source = property.source ? property.source.get() : &document_source;
    return static_cast<std::int64_t>(sheet->InstanceDecorators(*manager, *declarations, source).size());
}

} // namespace sharp
