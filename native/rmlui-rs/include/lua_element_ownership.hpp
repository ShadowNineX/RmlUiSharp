#pragma once

#include <RmlUi/Lua/LuaType.h>
#include "lua_element_borrow.hpp"
#include "lua_element_owner_records.hpp"
#include <RmlUi/Core/ElementDocument.h>
#include <RmlUi/Lua/Utilities.h>
#include <cstdio>
#include <limits>
#include <new>
#include <utility>
#include <vector>

namespace sharp_lua {

inline int create_direct_element(lua_State* state) {
    const char* tag = luaL_checkstring(state, 1);
    auto* storage = reserve_element_ticket<Rml::Element>(state);
    auto* interpreter = active_data_model_interpreter(state);
    if (!interpreter || !enroll_element_owner(storage, interpreter, false))
        return luaL_error(state, "Could not register a Lua-owned RmlUi element");

    bool created = false;
    try {
        std::unique_ptr<Rml::Element, DirectElementDeleter> element(new Rml::Element(tag));
        const auto ticket = capture_element(element.get());
        if (auto* owner = find_element_owner(storage, interpreter, false); owner && ticket.generation) {
            storage->ticket = ticket;
            owner->direct = std::move(element);
            created = true;
        }
    } catch (...) {}
    if (!created) {
        release_element_owner(state, storage);
        return luaL_error(state, "Could not create a Lua-owned RmlUi element");
    }
    return 1;
}

// Exact registry metatable comparison without string lookups in the factory return path.
inline char element_ptr_metatable_key;

inline void* test_element_ptr_storage(lua_State* state, int index) noexcept {
    if (lua_type(state, index) != LUA_TUSERDATA || !lua_checkstack(state, 2)
        || !lua_getmetatable(state, index))
        return nullptr;
    // Negative stack indices move after the metatable is pushed.
    void* storage = lua_touserdata(state, index < 0 && index > LUA_REGISTRYINDEX ? index - 1 : index);
    lua_pushlightuserdata(state, &element_ptr_metatable_key);
    lua_rawget(state, LUA_REGISTRYINDEX);
    const bool matches = lua_rawequal(state, -1, -2) != 0;
    lua_pop(state, 2);
    return matches ? storage : nullptr;
}

inline Rml::ElementPtr* test_element_ptr(lua_State* state, int index) noexcept {
    void* storage = test_element_ptr_storage(state, index);
    if (!storage)
        return nullptr;
    const auto owner = find_element_owner(storage, active_data_model_interpreter(state), true);
    return owner ? &owner->owned : nullptr;
}

inline Rml::ElementPtr* require_element_ptr(lua_State* state, int index) {
    if (auto* owner = test_element_ptr(state, index))
        return owner;
    luaL_argerror(state, index, "expected an RmlUi ElementPtr owner");
    return nullptr;
}

inline int collect_element_ptr(lua_State* state) {
    if (void* storage = test_element_ptr_storage(state, 1))
        release_element_owner(state, storage);
    return 0;
}

inline int equal_element_ptrs(lua_State* state) {
    const auto* left = test_element_ptr(state, 1);
    const auto* right = test_element_ptr(state, 2);
    lua_pushboolean(state, left && right && left == right);
    return 1;
}

inline int tostring_element_ptr(lua_State* state) {
    void* storage = test_element_ptr_storage(state, 1);
    char address[32];
    std::snprintf(address, sizeof(address), "%p", storage);
    lua_pushfstring(state, "ElementPtr (%s)", address);
    return 1;
}

inline void register_element_ptr(lua_State* state, int metatable) {
    lua_pushlightuserdata(state, &element_ptr_metatable_key);
    lua_pushvalue(state, metatable);
    lua_rawset(state, LUA_REGISTRYINDEX);
    lua_pushcfunction(state, collect_element_ptr);
    lua_setfield(state, metatable, "__gc");
    lua_pushcfunction(state, equal_element_ptrs);
    lua_setfield(state, metatable, "__eq");
    lua_pushcfunction(state, tostring_element_ptr);
    lua_setfield(state, metatable, "__tostring");
}

inline void* reserve_element_ptr(lua_State* state) {
    auto* storage = static_cast<void**>(lua_newuserdata(state, sizeof(void*)));
    *storage = nullptr;
    lua_pushlightuserdata(state, &element_ptr_metatable_key);
    lua_rawget(state, LUA_REGISTRYINDEX);
    if (lua_isnil(state, -1))
        luaL_error(state, "ElementPtr missing metatable");
    lua_setmetatable(state, -2);

    auto* interpreter = active_data_model_interpreter(state);
    if (!interpreter || !enroll_element_owner(storage, interpreter, true))
        luaL_error(state, "Could not register an RmlUi ElementPtr owner");
    return storage;
}

inline int create_document_element(lua_State* state, bool text) {
    const char* value = luaL_checkstring(state, 1);
    const auto receiver = check_element_ticket(state, lua_upvalueindex(2));
    void* storage = reserve_element_ptr(state);
    auto* document = rmlui_dynamic_cast<Rml::ElementDocument*>(require_element(state, receiver));
    if (!document)
        return luaL_error(state, "Expected an RmlUi Document");
    auto* interpreter = active_data_model_interpreter(state);
    bool created = false;
    try {
        Rml::ElementPtr element = text ? document->CreateTextNode(value) : document->CreateElement(value);
        if (auto* owner = find_element_owner(storage, interpreter, true)) {
            owner->owned = std::move(element);
            created = true;
        }
    } catch (...) {}
    if (!created) {
        release_element_owner(state, storage);
        return luaL_error(state, "Could not create an RmlUi ElementPtr");
    }
    return 1;
}

using ElementTickets = std::vector<ElementTicket>;

inline int collect_element_tickets(lua_State* state) {
#if LUA_VERSION_NUM < 502
    const auto size = lua_objlen(state, 1);
#else
    const auto size = lua_rawlen(state, 1);
#endif
    if (size != sizeof(ElementTickets*))
        return 0;
    auto** storage = static_cast<ElementTickets**>(luaL_testudata(state, 1, "RmlUi::Lua::ElementTickets"));
    if (storage)
        delete std::exchange(*storage, nullptr);
    return 0;
}

inline ElementTickets** reserve_element_tickets(lua_State* state) {
    auto** storage = static_cast<ElementTickets**>(lua_newuserdata(state, sizeof(ElementTickets*)));
    *storage = nullptr;
    if (luaL_newmetatable(state, "RmlUi::Lua::ElementTickets")) {
        lua_pushcfunction(state, collect_element_tickets);
        lua_setfield(state, -2, "__gc");
    }
    lua_setmetatable(state, -2);
    *storage = new (std::nothrow) ElementTickets;
    if (!*storage)
        luaL_error(state, "Could not allocate RmlUi element results");
    return storage;
}

template <typename Find>
inline bool snapshot_element_results(ElementTickets& result, Find find) noexcept {
    try {
        Rml::ElementList elements;
        find(elements);
        result.reserve(elements.size());
        for (auto* element : elements)
            result.push_back(capture_element(element));
        return true;
    } catch (...) {
        return false;
    }
}

inline int push_element_results(lua_State* state, const ElementTickets& result) {
    if (result.size() > static_cast<size_t>((std::numeric_limits<int>::max)()))
        return luaL_error(state, "Too many RmlUi element results");
    lua_createtable(state, static_cast<int>(result.size()), 0);
    for (size_t i = 0; i < result.size(); ++i) {
        push_element_ticket<Rml::Element>(state, result[i]);
        lua_rawseti(state, -2, static_cast<int>(i + 1));
    }
    return 1;
}

} // namespace sharp_lua
