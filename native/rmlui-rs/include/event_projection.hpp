#pragma once

#include <RmlUi/Core/Event.h>

namespace sharp {

RMLUICORE_API Rml::EventId checked_event_id(int id);
RMLUICORE_API Rml::String registered_event_type(int id);

RMLUICORE_API Rml::EventPtr instance_projected_event(Rml::Element& target, Rml::Element* current, const Rml::String& type,
    const Rml::Dictionary& parameters, int phase);

} // namespace sharp
