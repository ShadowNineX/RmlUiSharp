#pragma once

#include <RmlUi/Core/Element.h>
#include <RmlUi/Core/Variant.h>
#include <RmlUi/Lua/LuaType.h>
#include <RmlUi/Lua/Utilities.h>
#include "lua_element_borrow.hpp"
#include <climits>
#include <new>
#include <vector>

namespace sharp_lua {

// The native proxy classes only contained a raw owner. Use their existing metatables
// with an inline borrow instead. A generic LuaType<T>::check sees a null first word.
struct ElementProxy {
    void* reserved;
    const void* type;
    ElementTicket owner;
};

template<class T>
inline char element_proxy_tag;

inline bool proxy_size(lua_State* state, int index, size_t expected) {
    if (lua_type(state, index) != LUA_TUSERDATA)
        return false;
#if LUA_VERSION_NUM < 502
    return lua_objlen(state, index) == expected;
#else
    return lua_rawlen(state, index) == expected;
#endif
}

template<class T>
inline void push_element_proxy(lua_State* state, Rml::Element* element) {
    const auto owner = capture_element(element);
    require_element(state, owner);
    luaL_getmetatable(state, Rml::Lua::GetTClassName<T>());
    luaL_checktype(state, -1, LUA_TTABLE);
    new (lua_newuserdata(state, sizeof(ElementProxy))) ElementProxy{nullptr, &element_proxy_tag<T>, owner};
    lua_insert(state, -2);
    lua_setmetatable(state, -2);
}

template<class T>
inline Rml::Element* proxy_owner(lua_State* state, int index = 1) {
    if (!proxy_size(state, index, sizeof(ElementProxy)))
        luaL_error(state, "Invalid RmlUi element proxy");
    auto* proxy = static_cast<ElementProxy*>(luaL_checkudata(state, index, Rml::Lua::GetTClassName<T>()));
    if (proxy->type != &element_proxy_tag<T> || proxy->reserved)
        luaL_error(state, "Invalid RmlUi element proxy");
    return require_element(state, proxy->owner);
}

template<class T>
inline void init_element_proxy(lua_State* state, int metatable) {
    lua_pushcfunction(state, [](lua_State*) { return 0; });
    lua_setfield(state, metatable, "__gc");
    // Upstream equality compares the proxy instances, not their owners.
    lua_pushcfunction(state, [](lua_State* L) {
        lua_pushboolean(L, lua_rawequal(L, 1, 2));
        return 1;
    });
    lua_setfield(state, metatable, "__eq");
    lua_pushcfunction(state, [](lua_State* L) {
        proxy_owner<T>(L);
        lua_pushfstring(L, "%s (%p)", Rml::Lua::GetTClassName<T>(), lua_touserdata(L, 1));
        return 1;
    });
    lua_setfield(state, metatable, "__tostring");
}

inline int proxy_index(lua_State* state) {
    const auto number = lua_tonumber(state, 2);
    if (!(number >= 1 && number <= INT_MAX))
        return -1;
    return static_cast<int>(luaL_checkinteger(state, 2)) - 1;
}

// Construct owned data only after installing a finalizer. No C++ automatic
// container or borrowed dictionary iterator survives a Lua allocation/error.
struct ProxyKeys {
    static constexpr auto name = "RmlUiSharp.ElementProxyKeys";
    std::vector<Rml::String> keys;
    size_t cursor = 0;
};

struct ProxyValue {
    static constexpr auto name = "RmlUiSharp.ElementProxyValue";
    Rml::String text;
    Rml::Variant attribute;

    // PushVariant returns nil for all other types. Do not retain native effect
    // resources in temporary Lua userdata that can outlive the interpreter session.
    void copy_attribute(const Rml::Variant& source) {
        using V = Rml::Variant;
        switch (source.GetType()) {
        case V::BOOL: case V::BYTE: case V::CHAR: case V::INT: case V::INT64:
        case V::UINT: case V::UINT64: case V::FLOAT: case V::DOUBLE:
        case V::COLOURB: case V::COLOURF: case V::STRING: case V::VECTOR2: case V::VOIDPTR:
            attribute = source;
            break;
        default: break;
        }
    }
};

template<class T>
struct ProxyStorage {
    void* reserved;
    const void* tag;
    alignas(T) unsigned char storage[sizeof(T)];

    static ProxyStorage* test(lua_State* state, int index) {
        if (!proxy_size(state, index, sizeof(ProxyStorage)))
            return nullptr;
        auto* slot = static_cast<ProxyStorage*>(luaL_testudata(state, index, T::name));
        return slot && slot->tag == &element_proxy_tag<T> ? slot : nullptr;
    }

    T* get() { return std::launder(reinterpret_cast<T*>(storage)); }

    static int destroy(lua_State* state) {
        if (auto* slot = test(state, 1)) {
            slot->tag = nullptr;
            slot->get()->~T();
        }
        return 0;
    }

    static T* create(lua_State* state) {
        if (luaL_newmetatable(state, T::name)) {
            lua_pushcfunction(state, destroy);
            lua_setfield(state, -2, "__gc");
            lua_pushboolean(state, 0);
            lua_setfield(state, -2, "__metatable");
        }
        auto* slot = new (lua_newuserdata(state, sizeof(ProxyStorage))) ProxyStorage{};
        lua_insert(state, -2);
        lua_setmetatable(state, -2);
        auto* result = new (slot->storage) T{};
        slot->tag = &element_proxy_tag<T>;
        return result;
    }
};

template<class Proxy, class Collect>
inline int proxy_pairs(lua_State* state, lua_CFunction next, Collect collect) {
    lua_pushvalue(state, 1);
    auto* snapshot = ProxyStorage<ProxyKeys>::create(state);
    auto* owner = proxy_owner<Proxy>(state);
    bool failed = false;
    try {
        collect(*owner, snapshot->keys);
    } catch (...) {
        failed = true;
    }
    if (failed)
        return luaL_error(state, "Could not snapshot RmlUi element keys");
    lua_pushcclosure(state, next, 2);
    protect_element_closure(state);
    return 1;
}

template<class Proxy, class Read, class Push>
inline int next_proxy_pair(lua_State* state, Read read, Push push) {
    // Each call owns its own returned value, even if a finalizer resumes this iterator.
    auto* value = ProxyStorage<ProxyValue>::create(state);
    auto* slot = ProxyStorage<ProxyKeys>::test(state, lua_upvalueindex(2));
    if (!slot)
        return luaL_error(state, "Invalid RmlUi element iterator");
    auto* owner = proxy_owner<Proxy>(state, lua_upvalueindex(1));
    auto* snapshot = slot->get();
    while (snapshot->cursor < snapshot->keys.size()) {
        const auto& key = snapshot->keys[snapshot->cursor++];
        if (!read(*owner, key, *value))
            continue;
        lua_pushlstring(state, key.data(), key.size());
        push(state, *value);
        return 2;
    }
    return 0;
}

} // namespace sharp_lua
