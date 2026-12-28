#pragma once

#include <RmlUi/Core/Event.h>

namespace sharp {

RMLUICORE_API Rml::EventPtr instance_projected_event(Rml::Element& target, Rml::Element* current, const Rml::String& type,
    const Rml::Dictionary& parameters, int phase);

} // namespace sharp
