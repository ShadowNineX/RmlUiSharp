#pragma once

#include <RmlUi/Core/Event.h>
#include <cstdint>

namespace sharp {

RMLUICORE_API uint64_t observe_lua_event(Rml::Event& event);
RMLUICORE_API Rml::Event* resolve_lua_event(Rml::Event* event, uint64_t generation) noexcept;
RMLUICORE_API Rml::Element* lua_event_endpoint(Rml::Event& event, bool current) noexcept;

} // namespace sharp

#ifdef SHARP_LUA_EVENT_BORROW_IMPLEMENTATION
#include <RmlUi/Core/Element.h>
#include <limits>
#include <unordered_map>

namespace sharp {
namespace {

struct LuaEventObservation {
    uint64_t generation;
    Rml::ObserverPtr<Rml::Element> target;
    Rml::ObserverPtr<Rml::Element> current;
};

std::unordered_map<Rml::Event*, LuaEventObservation> lua_events;
uint64_t next_lua_event_generation = 0;

Rml::ObserverPtr<Rml::Element> observe_element(Rml::Element* element) {
    return element ? element->GetObserverPtr() : nullptr;
}

void forget_lua_event(Rml::Event& event) noexcept {
    lua_events.erase(&event);
}

void update_lua_event_current(Rml::Event& event, Rml::Element* element) {
    const auto found = lua_events.find(&event);
    if (found != lua_events.end())
        found->second.current = observe_element(element);
}

} // namespace

uint64_t observe_lua_event(Rml::Event& event) {
    const auto found = lua_events.find(&event);
    if (found != lua_events.end())
        return found->second.generation;
    if (next_lua_event_generation == (std::numeric_limits<uint64_t>::max)())
        return 0;

    const auto generation = ++next_lua_event_generation;
    lua_events.emplace(&event, LuaEventObservation{generation,
        observe_element(event.GetTargetElement()), observe_element(event.GetCurrentElement())});
    return generation;
}

Rml::Event* resolve_lua_event(Rml::Event* event, uint64_t generation) noexcept {
    const auto found = lua_events.find(event);
    return found != lua_events.end() && found->second.generation == generation ? event : nullptr;
}

Rml::Element* lua_event_endpoint(Rml::Event& event, bool current) noexcept {
    const auto found = lua_events.find(&event);
    if (found == lua_events.end())
        return nullptr;
    return (current ? found->second.current : found->second.target).get();
}

} // namespace sharp
#endif
