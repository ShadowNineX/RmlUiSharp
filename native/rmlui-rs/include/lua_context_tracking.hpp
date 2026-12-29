#pragma once

#include "lua_data_model_session.hpp"
#include <RmlUi/Core/Context.h>
#include <RmlUi/Lua/LuaType.h>
#include <cstdint>
#include <limits>
#include <new>
#include <unordered_map>

namespace sharp_lua {

struct ContextIdentity {
    Rml::Context* context;
    uint64_t generation;
};

inline std::unordered_map<Rml::Context*, uint64_t> context_generations;
inline uint64_t next_context_generation = 0;

inline void track_created_context(Rml::Context* context) {
    if (next_context_generation != std::numeric_limits<uint64_t>::max())
        context_generations.insert_or_assign(context, ++next_context_generation);
}

inline void forget_context(Rml::Context* context) {
    context_generations.erase(context);
}

inline void clear_context_generations() {
    context_generations.clear();
}

inline ContextIdentity* context_userdata(lua_State* state, int index) {
    return static_cast<ContextIdentity*>(luaL_checkudata(state, index, "Context"));
}

inline void require_active_context_interpreter(lua_State* state) {
    if (!active_data_model_interpreter(state))
        luaL_error(state, "RmlUi Lua interpreter is no longer active");
}

inline int equal_contexts(lua_State* state) {
    const auto* left = static_cast<ContextIdentity*>(luaL_testudata(state, 1, "Context"));
    const auto* right = static_cast<ContextIdentity*>(luaL_testudata(state, 2, "Context"));
    lua_pushboolean(state, left && right && left->context == right->context && left->generation == right->generation);
    return 1;
}

// Keep the Context userdata (rather than another native pointer) in a document collection's user value.
inline void set_document_collection_owner(lua_State* state, int collection, int owner) {
    lua_newtable(state);
    lua_pushvalue(state, owner);
    lua_rawseti(state, -2, 1);
#if LUA_VERSION_NUM < 502
    lua_setfenv(state, collection);
#else
    lua_setuservalue(state, collection);
#endif
}

} // namespace sharp_lua

namespace Rml::Lua {

template <>
inline int LuaType<Context>::push(lua_State* state, Context* context, bool) {
    sharp_lua::require_active_context_interpreter(state);
    const auto& generations = sharp_lua::context_generations;
    const auto found = generations.find(context);
    // ContextDestroy runs before document unload callbacks. Never issue a new ticket here.
    if (found == generations.end()) {
        lua_pushnil(state);
        return lua_gettop(state);
    }

    const uint64_t generation = found->second;
    auto* storage = lua_newuserdata(state, sizeof(sharp_lua::ContextIdentity));
    new (storage) sharp_lua::ContextIdentity{context, generation};
    luaL_getmetatable(state, "Context");
    lua_setmetatable(state, -2);
    return lua_gettop(state);
}

template <>
inline Context* LuaType<Context>::check(lua_State* state, int index) {
    sharp_lua::require_active_context_interpreter(state);
    const auto& identity = *sharp_lua::context_userdata(state, index);
    const auto& generations = sharp_lua::context_generations;
    const auto found = generations.find(identity.context);
    if (found != generations.end() && found->second == identity.generation)
        return identity.context;

    luaL_error(state, "RmlUi context is closed");
    return nullptr;
}

} // namespace Rml::Lua

namespace sharp_lua {

inline Rml::Context* check_document_collection_owner(lua_State* state, int index) {
    luaL_checkudata(state, index, "ContextDocumentsProxy");
#if LUA_VERSION_NUM < 502
    lua_getfenv(state, index);
#else
    lua_getuservalue(state, index);
#endif
    luaL_checktype(state, -1, LUA_TTABLE);
    lua_rawgeti(state, -1, 1);
    auto* context = Rml::Lua::LuaType<Rml::Context>::check(state, -1);
    lua_pop(state, 2);
    return context;
}

} // namespace sharp_lua
