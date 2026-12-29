#pragma once

#include <RmlUi/Core/Header.h>
#include <cstdint>

namespace Rml {
class Element;
}

namespace sharp {

// The plugin enables borrowing before constructing any eligible element. Enabling late fails
// while an element created before registration is alive.
RMLUICORE_API bool enable_lua_element_borrows() noexcept;
// Used after a failed plugin startup and after Core shutdown.
RMLUICORE_API void cancel_lua_element_borrows() noexcept;

// These functions only use the address as a registry key.
RMLUICORE_API uint64_t observe_lua_element(Rml::Element* element) noexcept;
RMLUICORE_API Rml::Element* resolve_lua_element(Rml::Element* element, uint64_t generation) noexcept;
RMLUICORE_API void retire_lua_element(Rml::Element* element) noexcept;

// Used by the Core constructor once native base initialization is complete.
void begin_lua_element_lifetime(Rml::Element* element) noexcept;
void end_lua_element_lifetime() noexcept;

} // namespace sharp
