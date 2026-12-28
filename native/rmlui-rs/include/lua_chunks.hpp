#pragma once

#include <RmlUi/Core/Log.h>
#include <RmlUi/Core/Plugin.h>
#include <algorithm>
#include <cstdint>
#include <cstring>
#include <limits>

namespace sharp_lua {
// Lua 5.5 limits fixed-result calls to 250 results. Use the same limit for every supported ABI.
constexpr int max_result_count = 250;

enum Kind : int { Nil, Boolean, Integer, Number, String };

struct Value {
    const char* text = nullptr;
    size_t length = 0;
    int64_t integer = 0;
    double number = 0;
    int kind = Nil;
};

enum class Action { Compile, Invoke, Release, Shutdown };
struct Request {
    Action action;
    const char* code = nullptr;
    const char* name = nullptr;
    const Value* arguments = nullptr;
    int argument_count = 0;
    int result_count = 0;
    int reference = 0;
    void* destination = nullptr;
    int (*write)(void*, int, const Value*) = nullptr;
    bool complete = false;
};

inline char chunk_registry_key;

inline bool push_registry(lua_State* state, bool create) {
    lua_pushlightuserdata(state, &chunk_registry_key);
    lua_rawget(state, LUA_REGISTRYINDEX);
    if (lua_istable(state, -1)) return true;
    lua_pop(state, 1);
    if (!create) return false;
    lua_newtable(state);
    lua_pushlightuserdata(state, &chunk_registry_key);
    lua_pushvalue(state, -2);
    lua_rawset(state, LUA_REGISTRYINDEX);
    return true;
}

inline bool push_value(lua_State* state, const Value& value) {
    switch (value.kind) {
    case Nil: lua_pushnil(state); return true;
    case Boolean: lua_pushboolean(state, value.integer != 0); return true;
    case Number: lua_pushnumber(state, value.number); return true;
    case String: lua_pushlstring(state, value.text, value.length); return true;
    case Integer:
#if LUA_VERSION_NUM >= 503
        if (value.integer < (std::numeric_limits<lua_Integer>::min)() || value.integer > (std::numeric_limits<lua_Integer>::max)()) return false;
        lua_pushinteger(state, static_cast<lua_Integer>(value.integer));
#else
        // All numbers on the older supported Lua ABIs use a double-compatible representation.
        if (value.integer < -9007199254740992LL || value.integer > 9007199254740992LL) return false;
        lua_pushnumber(state, static_cast<lua_Number>(value.integer));
#endif
        return true;
    default: return false;
    }
}

inline bool read_value(lua_State* state, int index, Value& value) {
    switch (lua_type(state, index)) {
    case LUA_TNIL: return true;
    case LUA_TBOOLEAN:
        value.kind = Boolean;
        value.integer = lua_toboolean(state, index);
        return true;
    case LUA_TNUMBER:
#if LUA_VERSION_NUM >= 503
        if (lua_isinteger(state, index)) {
            value.kind = Integer;
            value.integer = static_cast<int64_t>(lua_tointeger(state, index));
            return true;
        }
#endif
        value.kind = Number;
        value.number = lua_tonumber(state, index);
        return true;
    case LUA_TSTRING:
        value.kind = String;
        value.text = lua_tolstring(state, index, &value.length);
        return true;
    default: return false;
    }
}

// Only trivial local objects live in the protected C trampoline. Lua errors may longjmp out of it.
inline int dispatch(lua_State* state) {
    auto& request = *static_cast<Request*>(lua_touserdata(state, 1));
    if (request.action == Action::Shutdown) {
        if (push_registry(state, false)) {
            lua_pushlightuserdata(state, &chunk_registry_key);
            lua_pushnil(state);
            lua_rawset(state, LUA_REGISTRYINDEX);
        }
        request.complete = true;
        return 0;
    }
    if (request.action == Action::Compile) {
        push_registry(state, true);
        if (luaL_loadbuffer(state, request.code, std::strlen(request.code), request.name) != 0) return lua_error(state);
        request.reference = luaL_ref(state, 2);
        request.complete = true;
        return 0;
    }
    if (!push_registry(state, false)) return luaL_error(state, "The compiled Lua chunk no longer exists.");
    if (request.action == Action::Release) {
        luaL_unref(state, 2, request.reference);
        request.complete = true;
        return 0;
    }
    if (!lua_checkstack(state, (std::max)(request.argument_count, request.result_count) + 1))
        return luaL_error(state, "The Lua call exceeds the available stack capacity.");
    lua_rawgeti(state, 2, request.reference);
    if (!lua_isfunction(state, -1)) return luaL_error(state, "The compiled Lua chunk no longer exists.");
    for (int i = 0; i < request.argument_count; ++i)
        if (!push_value(state, request.arguments[i])) return luaL_error(state, "The Lua argument is not representable by this interpreter.");
    lua_call(state, request.argument_count, request.result_count); // Protected by the outer call in run().
    for (int i = 0; i < request.result_count; ++i) {
        Value snapshot;
        if (!read_value(state, i + 3, snapshot)) return luaL_error(state, "Only nil, Boolean, numeric and string Lua results are supported.");
        if (!request.write(request.destination, i, &snapshot)) return 0;
    }
    request.complete = true;
    return 0;
}

inline bool run(lua_State* state, Request& request) {
    if (!state || !lua_checkstack(state, 2)) return false;
    const struct StackBaseline {
        lua_State* state;
        int top;
        ~StackBaseline() { lua_settop(state, top); }
    } restore{state, lua_gettop(state)};
#if LUA_VERSION_NUM == 501
    const int status = lua_cpcall(state, &dispatch, &request);
#else
    // Lua 5.2+ pushes a light C function without allocating a closure when it has no upvalues.
    lua_pushcfunction(state, &dispatch);
    lua_pushlightuserdata(state, &request);
    const int status = lua_pcall(state, 1, 0, 0);
#endif
    if (status != 0) {
        const char* message = lua_type(state, -1) == LUA_TSTRING ? lua_tostring(state, -1) : "Lua reported a non-string error.";
        Rml::Log::Message(Rml::Log::LT_WARNING, "%s", message);
    }
    return status == 0 && request.complete;
}

class ChunkRegistryPlugin final : public Rml::Plugin {
    int GetEventClasses() override { return EVT_BASIC; }
    void OnShutdown() noexcept override {
        try {
            Request request{Action::Shutdown};
            run(Rml::Lua::Interpreter::GetLuaState(), request);
        } catch (...) {}
    }
};

inline ChunkRegistryPlugin registry_plugin;
} // namespace sharp_lua

extern "C" SHARP_EXPORT int rmlui_lua_compile_chunk(const char* code, const char* name) noexcept {
    try {
        if (!code || !name || static_cast<unsigned char>(*code) == 0x1b) return 0; // Text chunks only.
        sharp_lua::Request request{sharp_lua::Action::Compile};
        request.code = code;
        request.name = name;
        return sharp_lua::run(Rml::Lua::Interpreter::GetLuaState(), request) ? request.reference : 0;
    } catch (...) { return 0; }
}

extern "C" SHARP_EXPORT int rmlui_lua_call_chunk(int reference, const sharp_lua::Value* arguments, int argument_count,
    int result_count, void* destination, int (*write)(void*, int, const sharp_lua::Value*)) noexcept {
    try {
        if (reference <= 0 || argument_count < 0 || argument_count == (std::numeric_limits<int>::max)() ||
            result_count < 0 || result_count > sharp_lua::max_result_count || (!arguments && argument_count) || (!write && result_count)) return 0;
        sharp_lua::Request request{sharp_lua::Action::Invoke};
        request.reference = reference;
        request.arguments = arguments;
        request.argument_count = argument_count;
        request.result_count = result_count;
        request.destination = destination;
        request.write = write;
        return sharp_lua::run(Rml::Lua::Interpreter::GetLuaState(), request);
    } catch (...) { return 0; }
}

extern "C" SHARP_EXPORT int rmlui_lua_release_chunk(int reference) noexcept {
    try {
        if (reference <= 0) return 0;
        sharp_lua::Request request{sharp_lua::Action::Release};
        request.reference = reference;
        return sharp_lua::run(Rml::Lua::Interpreter::GetLuaState(), request);
    } catch (...) { return 0; }
}
