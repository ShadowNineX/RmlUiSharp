#pragma once

#include "lua_data_model_session.hpp"
#include "lua_tag_factory.hpp"
#include <RmlUi/Core/ElementInstancer.h>
#include <RmlUi/Core/StringUtilities.h>
#include <algorithm>
#include <cstring>
#include <unordered_map>
#include <utility>

namespace sharp_lua {

struct LuaTagRegistration {
    Rml::SharpLuaTags::Slot previous;
    Rml::ElementInstancer* current = nullptr;
};

struct LuaTagRoot {
    Rml::ElementInstancer* instancer;
    int reference;
};

void release_lua_tag_callback(lua_State* state, Rml::ElementInstancer& instancer) noexcept;

// Roots belong to the currently attached session, not to the most recent registration of each tag.
// Elements that already exist keep the instancer which created them.
inline std::unordered_map<Rml::String, LuaTagRegistration> lua_tag_registrations;
inline std::unordered_map<void*, LuaTagRoot> lua_tag_roots;
inline bool lua_tag_registration_active = false;
inline unsigned lua_tag_instancer_depth = 0;
inline char lua_tag_registry_key;

inline void set_lua_tag_registry_active(lua_State* state, bool active) {
    if (!state) return;
    lua_pushlightuserdata(state, &lua_tag_registry_key);
    if (active) lua_pushboolean(state, 1);
    else lua_pushnil(state);
    lua_rawset(state, LUA_REGISTRYINDEX);
}

inline bool lua_tag_registry_active(lua_State* state) {
    lua_pushlightuserdata(state, &lua_tag_registry_key);
    lua_rawget(state, LUA_REGISTRYINDEX);
    const bool active = lua_toboolean(state, -1) != 0;
    lua_pop(state, 1);
    return active;
}

struct LuaTagInstantiationScope {
    LuaTagInstantiationScope() { ++lua_tag_instancer_depth; }
    ~LuaTagInstantiationScope() { --lua_tag_instancer_depth; }
};

inline Rml::ElementInstancer** lua_tag_instancer_storage(lua_State* state, int index) {
    if (lua_type(state, index) != LUA_TUSERDATA)
        return nullptr;
#if LUA_VERSION_NUM < 502
    const auto size = lua_objlen(state, index);
#else
    const auto size = lua_rawlen(state, index);
#endif
    if (size != sizeof(Rml::ElementInstancer*))
        return nullptr;
    return static_cast<Rml::ElementInstancer**>(luaL_testudata(state, index, "ElementInstancer"));
}

inline int collect_lua_tag_instancer(lua_State* state) {
    auto** storage = lua_tag_instancer_storage(state, 1);
    // A detached host VM can finalize its own userdata while another VM is active.
    if (storage && (!lua_tag_registry_active(state) || lua_tag_roots.find(storage) == lua_tag_roots.end())) {
        if (auto* instancer = std::exchange(*storage, nullptr)) {
            release_lua_tag_callback(state, *instancer);
            delete instancer;
        }
    }
    return 0;
}

inline bool publish_lua_tag(const char* tag, size_t length, Rml::ElementInstancer** storage, int reference) noexcept {
    try {
        auto name = Rml::StringUtilities::ToLower(Rml::String(tag, length));
        const auto previous = Rml::SharpLuaTags::GetExactSlot(name);
        const auto registration = lua_tag_registrations.try_emplace(name);
        const auto instancer = *storage;
        try {
            if (reference != LUA_NOREF)
                lua_tag_roots.emplace(storage, LuaTagRoot{instancer, reference});
            Rml::Factory::RegisterElementInstancer(name, instancer);
        } catch (...) {
            if (reference != LUA_NOREF)
                lua_tag_roots.erase(storage);
            if (registration.second)
                lua_tag_registrations.erase(registration.first);
            return false;
        }

        auto& current = registration.first->second;
        if (registration.second || previous.instancer != current.current)
            current.previous = previous;
        current.current = instancer;
        return true;
    } catch (...) {
        return false;
    }
}

inline int register_lua_tag_protected(lua_State* state) {
    size_t length = 0;
    const char* tag = luaL_checklstring(state, 1, &length);
    if (std::memchr(tag, 0, length))
        return luaL_argerror(state, 1, "tag must not contain NUL");
    // Native controls require the fallback factory to create their internal elements.
    if (length == 1 && tag[0] == '*')
        return luaL_argerror(state, 1, "the native fallback tag '*' is reserved");

    auto** storage = lua_tag_instancer_storage(state, 2);
    if (!storage || !*storage)
        return luaL_argerror(state, 2, "expected a live ElementInstancer");

    int reference = LUA_NOREF;
    if (lua_tag_roots.find(storage) == lua_tag_roots.end()) {
        lua_pushvalue(state, 2);
        reference = luaL_ref(state, LUA_REGISTRYINDEX);
    }

    // Rooting the userdata can allocate and run Lua finalizers. Check the payload again.
    if (*storage && publish_lua_tag(tag, length, storage, reference))
        return 0;
    if (reference != LUA_NOREF)
        luaL_unref(state, LUA_REGISTRYINDEX, reference);
    return luaL_error(state, "Could not register the RmlUi element instancer");
}

inline int register_lua_tag(lua_State* state) {
    if (!active_data_model_interpreter(state))
        return luaL_error(state, "RmlUi Lua interpreter is no longer active");
    if (lua_tag_registration_active || lua_tag_instancer_depth)
        return luaL_error(state, "Cannot register a tag during Lua element instancing or another registration");

    const int arguments = lua_gettop(state);
    lua_pushcfunction(state, register_lua_tag_protected);
    lua_insert(state, 1);
    lua_tag_registration_active = true;
    const int status = lua_pcall(state, arguments, 0, 0);
    lua_tag_registration_active = false;
    if (status != 0)
        return lua_error(state);
    return 0;
}

inline void shutdown_lua_tags(lua_State* state) noexcept {
    for (const auto& entry : lua_tag_registrations) {
        auto previous = entry.second.previous;
        if (previous.present && std::any_of(lua_tag_roots.begin(), lua_tag_roots.end(), [&](const auto& root) {
            return root.second.instancer == previous.instancer;
        }))
            previous = {};
        Rml::SharpLuaTags::RestoreExactSlot(entry.first, entry.second.current, previous);
    }
    lua_tag_registrations.clear();

    while (!lua_tag_roots.empty()) {
        auto root = lua_tag_roots.extract(lua_tag_roots.begin());
        if (state) {
            release_lua_tag_callback(state, *root.mapped().instancer);
            luaL_unref(state, LUA_REGISTRYINDEX, root.mapped().reference);
        }
    }
}

} // namespace sharp_lua
