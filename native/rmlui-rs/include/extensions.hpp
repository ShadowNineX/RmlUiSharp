#pragma once

#include <RmlUi/Core/Core.h>

#if defined(rmlui_svg_entry)
#include <RmlUi/SVG/ElementSVG.h>
#include <SVG/SVGPlugin.h>
namespace extension = Rml::SVG;
#define RMLUI_PLUGIN_INITIALIZER rmlui_initialize_svg
#define RMLUI_ENSURE_SOURCE_OPERATION rmlui_svg_ensure_source_operation
using SourceElement = Rml::ElementSVG;
#elif defined(rmlui_lottie_entry)
#include <RmlUi/Lottie/ElementLottie.h>
#include <Lottie/LottiePlugin.h>
#include "lottie_image_files.hpp"
namespace extension = Rml::Lottie;
#define RMLUI_PLUGIN_INITIALIZER rmlui_initialize_lottie
#define RMLUI_ENSURE_SOURCE_OPERATION rmlui_lottie_ensure_source_operation
using SourceElement = Rml::ElementLottie;
#elif defined(rmlui_lua_entry)
#include <RmlUi/Lua/Lua.h>
#include <RmlUi/Lua/IncludeLua.h>
#include <RmlUi/Lua/Interpreter.h>
#include <mutex>
#include <unordered_set>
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

#if defined(rmlui_lua_entry)
#include "lua_chunks.hpp"
#include "lua_element_borrow_core.hpp"
#endif

// The managed builder calls this once, after native startup and before any
// context exists. The plugin and bridge link to the same shared engine.
extern "C" SHARP_EXPORT int RMLUI_PLUGIN_INITIALIZER() noexcept {
#if defined(rmlui_lua_entry)
    bool tracking = false;
#endif
    try {
        if (!Rml::GetRenderInterface() || Rml::GetVersion() != "6.3")
            return 0;
#if defined(rmlui_lua_entry)
        tracking = sharp::enable_lua_element_borrows();
        if (!tracking) return 0;
#endif
        extension::Initialise();
#if defined(rmlui_lua_entry)
        if (!Rml::Lua::Interpreter::GetLuaState()) {
            sharp::cancel_lua_element_borrows();
            return 0;
        }
        // RmlUi shuts plugins down in reverse registration order.
        Rml::RegisterPlugin(&sharp_lua::registry_plugin);
#endif
        return 1;
    } catch (...) {
#if defined(rmlui_lua_entry)
        if (tracking) sharp::cancel_lua_element_borrows();
#endif
        return 0;
    }
}

#if defined(rmlui_lottie_entry)
extern "C" SHARP_EXPORT int rmlui_initialize_lottie_with_file_interface() noexcept {
    try {
        if (rmlui_initialize_lottie() != 1) return 0;
        Rml::RegisterPlugin(&sharp_lottie::image_files_lifetime);
        sharp_lottie::external_image_loader = &sharp_lottie::load_external_image;
        return 1;
    } catch (...) {
        return 0;
    }
}
#endif

#if defined(RMLUI_ENSURE_SOURCE_OPERATION)
#include <RmlUi/Core/Context.h>
#include <cstdint>

namespace {
bool is_attached_source(SourceElement* source) {
    // A Lua-closed document retains its context until the next update, after detachment.
    auto* context = source->GetContext();
    auto* root = context ? context->GetRootElement() : nullptr;
    return root && root->Contains(source);
}

int ensure_source_loaded(Rml::Element* element) noexcept {
    try {
        auto* source = rmlui_dynamic_cast<SourceElement*>(element);
        if (!source) return 0;
        // Eager loading must have the owning document and its resource base.
        if (!is_attached_source(source)) return 2;
        source->EnsureSourceLoaded();
        return 1;
    } catch (...) {
        return -1;
    }
}
} // namespace

// Core resolves the lifetime-checked element and calls this operation synchronously.
extern "C" SHARP_EXPORT uintptr_t RMLUI_ENSURE_SOURCE_OPERATION() noexcept {
    return reinterpret_cast<uintptr_t>(&ensure_source_loaded);
}
#endif

#if defined(rmlui_svg_entry)
namespace {
int is_inline_svg(Rml::Element* element) noexcept {
    try {
        auto* svg = rmlui_dynamic_cast<Rml::ElementSVG*>(element);
        if (!svg || !is_attached_source(svg)) return 0;
        // Match ElementSVG::GetInnerRML and SetInnerRML without resolving an external file.
        return svg->GetAttribute<Rml::String>("src", "").empty();
    } catch (...) {
        return -1;
    }
}
} // namespace

extern "C" SHARP_EXPORT uintptr_t rmlui_svg_is_inline_operation() noexcept {
    return reinterpret_cast<uintptr_t>(&is_inline_svg);
}
#endif

#if defined(rmlui_lua_entry)
namespace {
std::mutex attached_lua_states_mutex;
std::unordered_set<lua_State*> attached_lua_states;
constexpr int lua_state_already_attached = 2;
} // namespace

extern "C" SHARP_EXPORT uintptr_t rmlui_lua_data_variable_writer() noexcept {
    return reinterpret_cast<uintptr_t>(&sharp_lua::write_data_variable);
}

extern "C" SHARP_EXPORT uintptr_t rmlui_lua_data_variable_inspector() noexcept {
    return reinterpret_cast<uintptr_t>(&sharp_lua::inspect_data_variable);
}

extern "C" SHARP_EXPORT uintptr_t rmlui_lua_data_variable_path_writer() noexcept {
    return reinterpret_cast<uintptr_t>(&sharp_lua::write_data_variable_path);
}
extern "C" SHARP_EXPORT uintptr_t rmlui_lua_data_variable_path_materializer() noexcept {
    return reinterpret_cast<uintptr_t>(&sharp_lua::materialize_data_variable_path);
}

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
    if (!state)
        return;
    {
        const std::lock_guard lock(attached_lua_states_mutex);
        attached_lua_states.erase(state);
    }
    lua_close(state);
}

extern "C" SHARP_EXPORT int rmlui_initialize_lua_state(lua_State* state) noexcept {
    bool tracking = false;
    bool reserved = false;
    try {
        if (!state || !Rml::GetRenderInterface() || Rml::GetVersion() != "6.3")
            return 0;
        {
            const std::lock_guard lock(attached_lua_states_mutex);
            // Globals can keep userdata from this session until the state closes.
            if (attached_lua_states.count(state))
                return lua_state_already_attached;
            tracking = sharp::enable_lua_element_borrows();
            if (!tracking) return 0;
            attached_lua_states.insert(state);
            reserved = true;
        }
        extension::Initialise(state);
        if (Rml::Lua::Interpreter::GetLuaState() == state) {
            Rml::RegisterPlugin(&sharp_lua::registry_plugin);
            return 1;
        }
    } catch (...) {}

    if (tracking) sharp::cancel_lua_element_borrows();
    if (reserved) {
        const std::lock_guard lock(attached_lua_states_mutex);
        attached_lua_states.erase(state);
    }
    return 0;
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

extern "C" SHARP_EXPORT int rmlui_lua_stack_depth() noexcept {
    auto* active = Rml::Lua::Interpreter::GetLuaState();
    return active ? lua_gettop(active) : -1;
}

extern "C" SHARP_EXPORT int rmlui_lua_matches_state(const lua_State* candidate) noexcept {
    const auto* active = Rml::Lua::Interpreter::GetLuaState();
    return active ? int(active == candidate) : -1;
}
#endif
