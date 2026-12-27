#pragma once

#include <RmlUi/Core/Core.h>

#if defined(rmlui_svg_entry)
#include <SVG/SVGPlugin.h>
namespace extension = Rml::SVG;
#define RMLUI_PLUGIN_INITIALIZER rmlui_initialize_svg
#elif defined(rmlui_lottie_entry)
#include <Lottie/LottiePlugin.h>
namespace extension = Rml::Lottie;
#define RMLUI_PLUGIN_INITIALIZER rmlui_initialize_lottie
#elif defined(rmlui_lua_entry)
#include <RmlUi/Lua/Lua.h>
#include <RmlUi/Lua/IncludeLua.h>
#include <RmlUi/Lua/Interpreter.h>
#if defined(SHARP_LUAJIT)
#include <luajit.h>
#endif
namespace extension = Rml::Lua;
#define RMLUI_PLUGIN_INITIALIZER rmlui_initialize_lua
#endif

#if defined(_WIN32)
#define SHARP_EXPORT __declspec(dllexport)
#else
#define SHARP_EXPORT __attribute__((visibility("default")))
#endif

// The managed builder calls this once, after native startup and before any
// context exists. The plugin and bridge link to the same shared engine.
extern "C" SHARP_EXPORT int RMLUI_PLUGIN_INITIALIZER() noexcept {
    try {
        if (!Rml::GetRenderInterface() || Rml::GetVersion() != "6.3")
            return 0;
        extension::Initialise();
        return 1;
    } catch (...) {
        return 0;
    }
}

#if defined(rmlui_lua_entry)
extern "C" SHARP_EXPORT const char* rmlui_lua_version() noexcept {
#if defined(SHARP_LUAJIT)
    return LUAJIT_VERSION;
#else
    return LUA_VERSION;
#endif
}

extern "C" SHARP_EXPORT lua_State* rmlui_lua_create_state() noexcept {
    try {
        auto* state = luaL_newstate();
        if (state)
            luaL_openlibs(state);
        return state;
    } catch (...) { return nullptr; }
}

extern "C" SHARP_EXPORT void rmlui_lua_close_state(lua_State* state) noexcept {
    if (state)
        lua_close(state);
}

extern "C" SHARP_EXPORT int rmlui_initialize_lua_state(lua_State* state) noexcept {
    try {
        if (!state || !Rml::GetRenderInterface() || Rml::GetVersion() != "6.3")
            return 0;
        extension::Initialise(state);
        return 1;
    } catch (...) { return 0; }
}

extern "C" SHARP_EXPORT int rmlui_lua_do_string(const char* code, const char* name) noexcept {
    try {
        return Rml::Lua::Interpreter::GetLuaState() && Rml::Lua::Interpreter::DoString(code, name);
    } catch (...) { return 0; }
}

extern "C" SHARP_EXPORT int rmlui_lua_load_file(const char* path) noexcept {
    try {
        return Rml::Lua::Interpreter::GetLuaState() && Rml::Lua::Interpreter::LoadFile(path);
    } catch (...) { return 0; }
}
#endif
