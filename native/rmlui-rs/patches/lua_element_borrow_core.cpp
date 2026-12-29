#include "lua_element_borrow_core.hpp"
#include <cstddef>
#include <limits>
#include <optional>
#include <unordered_map>

namespace sharp {
namespace {

using LuaElements = std::unordered_map<Rml::Element*, uint64_t>;

// Like the Core objects, access is confined to the active RmlUi thread. Keep generation
// numbers across successive UI sessions while removing an entry as soon as its object retires.
std::optional<LuaElements> lua_elements;
std::size_t live_elements = 0;
bool track_lua_elements = false;
uint64_t last_lua_element_generation = 0;

} // namespace

bool enable_lua_element_borrows() noexcept {
    if (track_lua_elements || live_elements != 0) return false;
    track_lua_elements = true;
    return true;
}

void begin_lua_element_lifetime(Rml::Element* element) noexcept {
    ++live_elements;
    if (!track_lua_elements) return;
    if (last_lua_element_generation == (std::numeric_limits<uint64_t>::max)()) {
        retire_lua_element(element);
        return;
    }

    try {
        if (!lua_elements) lua_elements.emplace();
        const auto generation = last_lua_element_generation + 1;
        lua_elements->insert_or_assign(element, generation);
        last_lua_element_generation = generation;
    } catch (...) {
        // Native construction still succeeds. Lua cannot borrow an unregistered address.
        retire_lua_element(element);
    }
}

void end_lua_element_lifetime() noexcept {
    --live_elements;
}

void cancel_lua_element_borrows() noexcept {
    lua_elements.reset();
    track_lua_elements = false;
}

uint64_t observe_lua_element(Rml::Element* element) noexcept {
    if (!lua_elements || !element) return 0;
    const auto found = lua_elements->find(element);
    return found == lua_elements->end() ? 0 : found->second;
}

Rml::Element* resolve_lua_element(Rml::Element* element, uint64_t generation) noexcept {
    return generation != 0 && observe_lua_element(element) == generation ? element : nullptr;
}

void retire_lua_element(Rml::Element* element) noexcept {
    if (lua_elements) lua_elements->erase(element);
}

} // namespace sharp
