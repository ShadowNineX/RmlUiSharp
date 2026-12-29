#pragma once

#include "lua_element_proxy.hpp"

namespace sharp_lua {

// The receiver is rooted in slot 1 for property access and in upvalue 2 for
// methods. Creating result storage can run Lua finalizers and destroy its owner.
template<class T>
inline T* resolve_receiver(lua_State* state, ElementTicket ticket) {
    auto* receiver = ::rmlui_dynamic_cast<T*>(require_element(state, ticket));
    if (!receiver)
        luaL_error(state, "Expected %s", Rml::Lua::GetTClassName<T>());
    return receiver;
}

template<class T, class Read>
inline int read_element_string(lua_State* state, Read read) {
    const auto receiver = check_element_ticket(state, 1);
    auto* result = ProxyStorage<ProxyValue>::create(state);
    auto* live = resolve_receiver<T>(state, receiver);
    bool failed = false;
    try {
        result->text = read(*live);
    } catch (...) {
        failed = true;
    }
    if (failed)
        return luaL_error(state, "Could not read the RmlUi element string");
    // Match the native getter's nul-terminated result, even for an embedded nul.
    lua_pushstring(state, result->text.c_str());
    return 1;
}

inline int read_element_attribute(lua_State* state, const char* name) {
    const auto receiver = check_element_ticket(state, lua_upvalueindex(2));
    auto* result = ProxyStorage<ProxyValue>::create(state);
    auto* live = require_element(state, receiver);
    bool failed = false;
    try {
        if (const auto* attribute = live->GetAttribute(name))
            result->copy_attribute(*attribute);
    } catch (...) {
        failed = true;
    }
    if (failed)
        return luaL_error(state, "Could not read the RmlUi element attribute");
    Rml::Lua::PushVariant(state, &result->attribute);
    return 1;
}

template<class T>
inline int read_element_selection(lua_State* state) {
    const auto receiver = check_element_ticket(state, lua_upvalueindex(2));
    auto* result = ProxyStorage<ProxyValue>::create(state);
    auto* live = resolve_receiver<T>(state, receiver);
    int first = 0, last = 0;
    bool failed = false;
    try {
        live->GetSelection(&first, &last, &result->text);
    } catch (...) {
        failed = true;
    }
    if (failed)
        return luaL_error(state, "Could not read the RmlUi selection");
    Rml::Lua::PushIndex(state, first);
    Rml::Lua::PushIndex(state, last);
    lua_pushstring(state, result->text.c_str());
    return 3;
}

} // namespace sharp_lua
