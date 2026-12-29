#pragma once

// Included by the guarded LuaType.inl after LuaType<T> is declared. Keep every
// element view on the same representation, including inherited method tables.
#include "lua_data_model_session.hpp"
#include "lua_element_borrow_core.hpp"
#include "lua_element_owner_records.hpp"
#include <RmlUi/Core/ElementDocument.h>
#include <RmlUi/Core/ElementText.h>
#include <RmlUi/Core/Elements/ElementForm.h>
#include <RmlUi/Core/Elements/ElementFormControl.h>
#include <RmlUi/Core/Elements/ElementFormControlInput.h>
#include <RmlUi/Core/Elements/ElementFormControlSelect.h>
#include <RmlUi/Core/Elements/ElementFormControlTextArea.h>
#include <RmlUi/Core/Elements/ElementTabSet.h>
#include <cstdint>
#include <cstdio>
#include <cstring>
#include <new>
#include <type_traits>

namespace sharp_lua {

template <typename T>
inline constexpr bool element_view =
    std::is_same_v<T, Rml::Element> || std::is_same_v<T, Rml::ElementDocument> ||
    std::is_same_v<T, Rml::ElementText> || std::is_same_v<T, Rml::ElementForm> ||
    std::is_same_v<T, Rml::ElementFormControl> || std::is_same_v<T, Rml::ElementFormControlInput> ||
    std::is_same_v<T, Rml::ElementFormControlSelect> || std::is_same_v<T, Rml::ElementFormControlTextArea> ||
    std::is_same_v<T, Rml::ElementTabSet>;

struct ElementTicket {
    Rml::Element* element = nullptr;
    uint64_t generation = 0;
};

inline ElementTicket capture_element(Rml::Element* element) noexcept {
    return {element, sharp::observe_lua_element(element)};
}

inline char element_cookie;
struct ElementUserdata {
    // The pinned checks for other types read the first word of foreign userdata.
    void* unused = nullptr;
    const void* cookie = &element_cookie;
    const void* metatable = nullptr;
    ElementTicket ticket;
};

static_assert(std::is_trivially_copyable_v<ElementUserdata>);

inline ElementUserdata* element_userdata(lua_State* state, int index) {
    if (lua_type(state, index) != LUA_TUSERDATA) return nullptr;
#if LUA_VERSION_NUM < 502
    const auto size = lua_objlen(state, index);
#else
    const auto size = lua_rawlen(state, index);
#endif
    if (size != sizeof(ElementUserdata)) return nullptr;
    auto* storage = lua_touserdata(state, index);
    ElementUserdata copy;
    std::memcpy(&copy, storage, sizeof(copy));
    if (copy.cookie != &element_cookie || !lua_getmetatable(state, index)) return nullptr;
    const bool matches = copy.metatable == lua_topointer(state, -1);
    lua_pop(state, 1);
    return matches ? static_cast<ElementUserdata*>(storage) : nullptr;
}

inline Rml::Element* require_element(lua_State* state, ElementTicket ticket) {
    if (!active_data_model_interpreter(state))
        luaL_error(state, "RmlUi Lua interpreter is no longer active");
    if (auto* element = sharp::resolve_lua_element(ticket.element, ticket.generation))
        return element;
    luaL_error(state, "RmlUi element has expired");
    return nullptr;
}

inline ElementTicket check_element_ticket(lua_State* state, int index) {
    auto* value = element_userdata(state, index);
    if (!value) luaL_error(state, "Invalid RmlUi element userdata");
    const auto ticket = value->ticket;
    require_element(state, ticket);
    return ticket;
}

template <typename T>
inline T* check_element(lua_State* state, int index) {
    // The base binding accepts nil for InsertBefore and returns nil for unrelated receivers.
    if constexpr (std::is_same_v<T, Rml::Element>) {
        auto* value = element_userdata(state, index);
        return value ? require_element(state, value->ticket) : nullptr;
    } else {
        auto* value = element_userdata(state, index);
        if (!value) luaL_error(state, "Invalid RmlUi element userdata");
        auto* element = require_element(state, value->ticket);
        if (auto* typed = ::rmlui_dynamic_cast<T*>(element)) return typed;
        luaL_error(state, "Expected %s", Rml::Lua::GetTClassName<T>());
        return nullptr;
    }
}

template <typename T>
inline ElementUserdata* reserve_element_ticket(lua_State* state) {
    static_assert(element_view<T>);
    if (!active_data_model_interpreter(state))
        luaL_error(state, "RmlUi Lua interpreter is no longer active");
    luaL_getmetatable(state, Rml::Lua::GetTClassName<T>());
    if (!lua_istable(state, -1))
        luaL_error(state, "Missing %s metatable", Rml::Lua::GetTClassName<T>());
    auto* value = new (lua_newuserdata(state, sizeof(ElementUserdata))) ElementUserdata{};
    value->metatable = lua_topointer(state, -2);
    lua_insert(state, -2);
    lua_setmetatable(state, -2);
    return value;
}

template <typename T>
inline int push_element_ticket(lua_State* state, ElementTicket ticket) {
    if (!ticket.element || !ticket.generation) {
        lua_pushnil(state);
        return lua_gettop(state);
    }
    auto* value = reserve_element_ticket<T>(state);
    // Allocation may have run finalizers. Never recapture by address here.
    auto* current = sharp::resolve_lua_element(ticket.element, ticket.generation);
    if (current && ::rmlui_dynamic_cast<T*>(current)) {
        value->ticket = ticket;
    } else {
        lua_pop(state, 1);
        lua_pushnil(state);
    }
    return lua_gettop(state);
}

template <typename T>
inline int cast_element(lua_State* state) {
    const auto ticket = check_element_ticket(state, 1);
    push_element_ticket<T>(state, ticket);
    return 1;
}

inline int equal_elements(lua_State* state) {
    const auto* left = element_userdata(state, 1);
    const auto* right = element_userdata(state, 2);
    lua_pushboolean(state, left && right && left->ticket.generation &&
        left->ticket.generation == right->ticket.generation && left->ticket.element == right->ticket.element);
    return 1;
}

inline int collect_element(lua_State* state) {
    if (auto* value = element_userdata(state, 1)) {
        value->ticket = {};
        release_element_owner(state, value);
    }
    return 0;
}

template <typename T>
inline int element_tostring(lua_State* state) {
    auto* element = check_element<T>(state, 1);
    char text[32];
    std::snprintf(text, sizeof(text), "%p", static_cast<void*>(element));
    lua_pushfstring(state, "%s (%s)", Rml::Lua::GetTClassName<T>(), text);
    return 1;
}

template <typename T>
inline int invoke_element_method(lua_State* state) {
    using Method = typename Rml::Lua::LuaType<T>::RegType;
    auto* method = static_cast<Method*>(lua_touserdata(state, lua_upvalueindex(1)));
    auto* element = check_element<T>(state, lua_upvalueindex(2));
    if (!method || !element) {
        lua_pushnil(state);
        return 1;
    }
    return method->func(state, element);
}

template <typename T>
inline int element_thunk(lua_State* state) {
    if (!element_userdata(state, 1)) {
        lua_pushnil(state);
        return 1;
    }
    // Preserve the original argument numbering and root self for the full call.
    // In particular, Element.new() may have no other Lua references.
    lua_pushvalue(state, lua_upvalueindex(1));
    lua_pushvalue(state, 1);
    lua_pushcclosure(state, invoke_element_method<T>, 2);
    lua_replace(state, 1);
    return call_with_element_owners(state, lua_gettop(state) - 1);
}

} // namespace sharp_lua
