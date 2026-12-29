#pragma once

#include "lua_data_model_session.hpp"
#include "lua_event_borrow_core.hpp"
#include <RmlUi/Lua/LuaType.h>
#include <cstdio>
#include <new>

namespace sharp_lua {

struct EventIdentity {
    Rml::Event* event;
    uint64_t generation;
};

inline const EventIdentity* event_identity(lua_State* state, int index) {
    if (lua_type(state, index) != LUA_TUSERDATA)
        return nullptr;
#if LUA_VERSION_NUM < 502
    const auto size = lua_objlen(state, index);
#else
    const auto size = lua_rawlen(state, index);
#endif
    if (size != sizeof(EventIdentity))
        return nullptr;
    return static_cast<const EventIdentity*>(luaL_testudata(state, index, "Event"));
}

inline int equal_event_identities(lua_State* state) {
    const auto* left = event_identity(state, 1);
    const auto* right = event_identity(state, 2);
    lua_pushboolean(state, left && right && left->event == right->event && left->generation == right->generation);
    return 1;
}

inline Rml::Event* check_event(lua_State* state, int index) {
    if (!active_data_model_interpreter(state))
        luaL_error(state, "RmlUi Lua interpreter is no longer active");

    const auto* identity = event_identity(state, index);
    if (!identity)
        luaL_error(state, "Invalid RmlUi event userdata");

    if (auto* event = sharp::resolve_lua_event(identity->event, identity->generation))
        return event;
    luaL_error(state, "RmlUi event has ended");
    return nullptr;
}

inline int event_tostring(lua_State* state) {
    auto* event = check_event(state, 1);
    char text[32];
    std::snprintf(text, sizeof(text), "%p", static_cast<void*>(event));
    lua_pushfstring(state, "Event (%s)", text);
    return 1;
}

// The native event keeps its existing owner. The proxy retains only its Lua identity.
inline void set_event_parameters_owner(lua_State* state, int proxy, int event) {
    lua_newtable(state);
    lua_pushvalue(state, event);
    lua_rawseti(state, -2, 1);
#if LUA_VERSION_NUM < 502
    lua_setfenv(state, proxy);
#else
    lua_setuservalue(state, proxy);
#endif
}

inline void push_event_parameters_owner(lua_State* state, int proxy) {
    luaL_checkudata(state, proxy, "EventParametersProxy");
#if LUA_VERSION_NUM < 502
    lua_getfenv(state, proxy);
#else
    lua_getuservalue(state, proxy);
#endif
    luaL_checktype(state, -1, LUA_TTABLE);
    lua_rawgeti(state, -1, 1);
    lua_remove(state, -2);
}

} // namespace sharp_lua

namespace Rml::Lua {

template <>
inline int LuaType<Event>::push(lua_State* state, Event* event, bool) {
    if (!event) {
        lua_pushnil(state);
        return lua_gettop(state);
    }
    const auto generation = sharp::observe_lua_event(*event);
    if (!generation)
        return luaL_error(state, "RmlUi event identity space is exhausted");

    luaL_getmetatable(state, "Event");
    if (lua_isnil(state, -1))
        return luaL_error(state, "Event missing metatable");
    const auto metatable = lua_gettop(state);
    auto* storage = lua_newuserdata(state, sizeof(sharp_lua::EventIdentity));
    new (storage) sharp_lua::EventIdentity{event, generation};
    lua_pushvalue(state, metatable);
    lua_setmetatable(state, -2);
    lua_remove(state, metatable);
    return lua_gettop(state);
}

template <>
inline Event* LuaType<Event>::check(lua_State* state, int index) {
    return sharp_lua::check_event(state, index);
}

} // namespace Rml::Lua
