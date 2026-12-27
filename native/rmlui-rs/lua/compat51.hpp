#pragma once

extern "C" {
#include <lua.h>
#include <lauxlib.h>
}

#define LUA_OK 0

static inline lua_Integer sharp_lua_tointegerx(lua_State* state, int index, int* is_number) {
    const int valid = lua_isnumber(state, index);
    if (is_number) *is_number = valid;
    return valid ? lua_tointeger(state, index) : 0;
}

static inline void sharp_luaL_traceback(lua_State* state, lua_State* source, const char* message, int level) {
    if (state != source) { lua_pushstring(state, message ? message : ""); return; }
    lua_getglobal(state, "debug");
    if (!lua_istable(state, -1)) { lua_pop(state, 1); lua_pushstring(state, message ? message : ""); return; }
    lua_getfield(state, -1, "traceback");
    lua_remove(state, -2);
    if (!lua_isfunction(state, -1)) { lua_pop(state, 1); lua_pushstring(state, message ? message : ""); return; }
    lua_pushstring(state, message ? message : "");
    lua_pushinteger(state, level + 1);
    lua_call(state, 2, 1);
}

// Lua 5.1 lacks these 5.2 auxiliary functions used by the RmlUi bindings.
static inline void sharp_luaL_setfuncs(lua_State* state, const luaL_Reg* functions, int upvalues) {
    luaL_checkstack(state, upvalues, "too many upvalues");
    for (const luaL_Reg* item = functions; item->name; ++item) {
        for (int i = 0; i < upvalues; ++i) lua_pushvalue(state, -upvalues);
        lua_pushcclosure(state, item->func, upvalues);
        lua_setfield(state, -(upvalues + 2), item->name);
    }
    lua_pop(state, upvalues);
}

static inline void* sharp_luaL_testudata(lua_State* state, int index, const char* name) {
    void* value = lua_touserdata(state, index);
    if (!value || !lua_getmetatable(state, index)) return nullptr;
    luaL_getmetatable(state, name);
    const bool equal = lua_rawequal(state, -1, -2) != 0;
    lua_pop(state, 2);
    return equal ? value : nullptr;
}

#define luaL_setfuncs sharp_luaL_setfuncs
#define luaL_testudata sharp_luaL_testudata
#define lua_tointegerx sharp_lua_tointegerx
#define luaL_traceback sharp_luaL_traceback
