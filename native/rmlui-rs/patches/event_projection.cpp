#include "event_projection.hpp"
#include "EventSpecification.h"
#include <RmlUi/Core/Element.h>
#include <RmlUi/Core/Factory.h>
#include <cmath>
#include <stdexcept>

namespace sharp {
namespace {

const Rml::EventSpecification& find_event_specification(const Rml::String& type) {
    // The pinned registry stores a bounded, contiguous sequence. Get() returns
    // the invalid specification at the first unassigned ID without registering a type.
    for (int id = 1; id < int(Rml::EventId::MaxNumIds); ++id) {
        const auto& spec = Rml::EventSpecificationInterface::Get(static_cast<Rml::EventId>(id));
        if (spec.id == Rml::EventId::Invalid) break;
        if (spec.type == type) return spec;
    }
    throw std::invalid_argument("Register a custom event type before projecting it.");
}

bool finite_mouse_parameter(const Rml::Variant& value) {
    switch (value.GetType()) {
    case Rml::Variant::INT:
    case Rml::Variant::INT64:
    case Rml::Variant::UINT:
    case Rml::Variant::UINT64:
    case Rml::Variant::FLOAT:
    case Rml::Variant::DOUBLE: {
        float coordinate = 0;
        return value.GetInto(coordinate) && std::isfinite(coordinate);
    }
    default: return false;
    }
}

void check_mouse_parameters(const Rml::Dictionary& parameters) {
    const auto* x = Rml::GetIf(parameters, "mouse_x");
    const auto* y = Rml::GetIf(parameters, "mouse_y");
    if ((x || y) && (!x || !y || !finite_mouse_parameter(*x) || !finite_mouse_parameter(*y)))
        throw std::invalid_argument("Event projection requires both mouse coordinates to be finite numbers.");
}

} // namespace

Rml::EventId checked_event_id(int id) {
    if (id > 0 && id < int(Rml::EventId::MaxNumIds)) {
        const auto event_id = static_cast<Rml::EventId>(id);
        if (Rml::EventSpecificationInterface::Get(event_id).id == event_id)
            return event_id;
    }
    throw std::invalid_argument("The event ID is not registered in this session.");
}

Rml::String registered_event_type(int id) {
    return Rml::EventSpecificationInterface::Get(checked_event_id(id)).type;
}

Rml::EventPtr instance_projected_event(Rml::Element& target, Rml::Element* current, const Rml::String& type,
    const Rml::Dictionary& parameters, int phase) {
    const auto* doc = target.GetOwnerDocument();
    if (!doc || !target.GetContext() || (current && current->GetOwnerDocument() != doc))
        throw std::invalid_argument("Event projection requires attached elements in the same document.");

    switch (phase) {
    case int(Rml::EventPhase::None):
        if (current) throw std::invalid_argument("An event with no phase cannot have a current element.");
        break;
    case int(Rml::EventPhase::Capture):
    case int(Rml::EventPhase::Target):
    case int(Rml::EventPhase::Bubble):
        if (!current) throw std::invalid_argument("This event phase requires a current element.");
        break;
    default: throw std::invalid_argument("Invalid event projection phase.");
    }
    check_mouse_parameters(parameters);

    const auto& spec = find_event_specification(type);
    auto event = Rml::Factory::InstanceEvent(&target, spec.id, type, parameters, spec.interruptible);
    if (!event) throw std::runtime_error("The native event instancer declined the event.");
    event->SetPhase(static_cast<Rml::EventPhase>(phase));
    event->SetCurrentElement(current);
    check_mouse_parameters(event->GetParameters());
    return event;
}

} // namespace sharp
