#include "LuaPlugin.h"
#include <RmlUi/Lua/IncludeLua.h>
#include <RmlUi/Lua/Interpreter.h>

#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <memory>

namespace {

bool check(bool condition, const char* message)
{
    if (!condition)
        std::fprintf(stderr, "%s\n", message);
    return condition;
}

} // namespace

// Link the guarded upstream Interpreter.cpp with a fixture-owned Lua VM.
// The shipped Lua module keeps both the provider and the raw Lua stack private.
lua_State* Rml::Lua::LuaPlugin::GetLuaState()
{
    static const std::unique_ptr<lua_State, decltype(&lua_close)> state(luaL_newstate(), lua_close);
    return state.get();
}

namespace {

bool BeginAndEndInterpreterCall()
{
    namespace Interpreter = Rml::Lua::Interpreter;
    lua_State* lua = Interpreter::GetLuaState();
    if (!check(lua != nullptr, "Could not create the fixture Lua state"))
        return false;

    // luaL_ref creates the registry reference consumed by Interpreter::BeginCall.
    constexpr char script[] = "local number, text = ...; return number * 2, text .. '#call', true";
    if (!check(luaL_loadstring(lua, script) == 0, "Could not compile the fixture Lua chunk"))
        return false;
    const int reference = luaL_ref(lua, LUA_REGISTRYINDEX);
    lua_pushliteral(lua, "sentinel");
    lua_pushinteger(lua, -1);

    Interpreter::BeginCall(reference);
    if (!check(lua_gettop(lua) == 1 && lua_isfunction(lua, 1),
            "BeginCall did not clear the stack and push a function"))
        return false;
    lua_rawgeti(lua, LUA_REGISTRYINDEX, reference);
    if (!check(lua_rawequal(lua, 1, 2) != 0, "BeginCall pushed a different registry value"))
        return false;
    lua_pop(lua, 1);

    lua_pushinteger(lua, 21);
    lua_pushliteral(lua, "rml");
    if (!check(Interpreter::ExecuteCall(2, 3), "Could not call the registry function") ||
        !check(lua_gettop(lua) == 3 && lua_type(lua, 1) == LUA_TNUMBER && lua_tointeger(lua, 1) == 42 &&
                lua_type(lua, 2) == LUA_TSTRING && std::strcmp(lua_tostring(lua, 2), "rml#call") == 0 &&
                lua_isboolean(lua, 3) && lua_toboolean(lua, 3) != 0,
            "Call did not return the expected ordered results"))
        return false;

    Interpreter::EndCall();
    if (!check(lua_gettop(lua) == 3 && lua_isboolean(lua, 3) && lua_toboolean(lua, 3) != 0,
            "EndCall with the default count removed a result"))
        return false;
    Interpreter::EndCall(2);
    if (!check(lua_gettop(lua) == 1 && lua_type(lua, 1) == LUA_TNUMBER && lua_tointeger(lua, 1) == 42,
            "EndCall did not pop exactly the two topmost results"))
        return false;
    Interpreter::EndCall(1);
    return check(lua_gettop(lua) == 0, "EndCall did not pop the remaining result");
}

} // namespace

int main()
{
    return BeginAndEndInterpreterCall() ? EXIT_SUCCESS : EXIT_FAILURE;
}
