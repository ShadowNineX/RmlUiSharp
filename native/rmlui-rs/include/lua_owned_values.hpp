#pragma once

// Included by the private LuaType.inl overlay, after LuaType<T> is declared.
#include <RmlUi/Core/Types.h>
#include <cstring>
#include <new>
#include <type_traits>

namespace sharp_lua {

template <typename T>
inline constexpr bool owned_value_type = std::is_same_v<T, Rml::Vector2f> ||
    std::is_same_v<T, Rml::Vector2i> || std::is_same_v<T, Rml::Colourb> || std::is_same_v<T, Rml::Colourf>;

template <typename T>
inline char owned_value_cookie;

struct OwnedValueHeader {
    // Foreign pointer-based LuaType specializations see a null slot.
    void* unused;
    const void* cookie;
    const void* metatable;
};

template <typename T>
struct OwnedValue {
    OwnedValueHeader header;
    T value;
};

// Never use the first pointer of arbitrary userdata as a C++ value. Only our
// own live slot with the exact original metatable contains inline components.
template <typename T>
inline OwnedValue<T>* test_owned_value(lua_State* state, int index) {
    static_assert(owned_value_type<T> && std::is_standard_layout_v<OwnedValue<T>>);
    if (lua_type(state, index) != LUA_TUSERDATA) return nullptr;
#if LUA_VERSION_NUM < 502
    const auto size = lua_objlen(state, index);
#else
    const auto size = lua_rawlen(state, index);
#endif
    if (size != sizeof(OwnedValue<T>)) return nullptr;
    auto* storage = lua_touserdata(state, index);
    OwnedValueHeader header;
    std::memcpy(&header, storage, sizeof(header));
    if (header.cookie != &owned_value_cookie<T> || !lua_getmetatable(state, index)) return nullptr;
    const bool matches = header.metatable == lua_topointer(state, -1);
    lua_pop(state, 1);
    return matches ? static_cast<OwnedValue<T>*>(storage) : nullptr;
}

template <typename T>
inline bool push_owned_value(lua_State* state, const T& value) {
    static_assert(owned_value_type<T> && std::is_trivially_copyable_v<T>);
    using Binding = Rml::Lua::LuaType<T>;
    if (!lua_checkstack(state, 3)) return false;
    luaL_getmetatable(state, Rml::Lua::GetTClassName<T>());
    if (!lua_istable(state, -1)) return false;
    lua_pushliteral(state, "__gc");
    lua_rawget(state, -2);
    if (lua_tocfunction(state, -1) != &Binding::gc_T) return false;
    lua_pop(state, 1);
    const auto* metatable = lua_topointer(state, -1);
    auto* storage = lua_newuserdata(state, sizeof(OwnedValue<T>));
    new (storage) OwnedValue<T>{{nullptr, &owned_value_cookie<T>, metatable}, value};
    lua_insert(state, -2);
    lua_setmetatable(state, -2);
    return true;
}

} // namespace sharp_lua
