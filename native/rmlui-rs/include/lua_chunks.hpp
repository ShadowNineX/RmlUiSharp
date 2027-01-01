#pragma once

#include <RmlUi/Core/Log.h>
#include <RmlUi/Core/Plugin.h>
#include <RmlUi/Core/Variant.h>
#include <RmlUi/Lua/Utilities.h>
#include "lua_data_model_session.hpp"
#include "lua_context_tracking.hpp"
#include "lua_element_owner_records.hpp"
#include "lua_registered_tags.hpp"
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <limits>
#include <new>

namespace sharp_lua {
// Lua 5.5 limits fixed-result calls to 250 results. Use the same limit for every supported ABI.
constexpr int max_result_count = 250;

// Matches LuaChunkInterop.LuaValueKind. FunctionReference is valid only for Invoke arguments.
enum Kind : int { Nil, Boolean, Integer, Number, String, Index, Vector2, Color, ColorF, IntegerVector2, FunctionReference = 10 };

struct Value {
    const char* text = nullptr;
    size_t length = 0;
    int64_t integer = 0;
    double number = 0;
    int kind = Nil;
};

enum class Action { Compile, CaptureGlobal, Invoke, Release, SetGlobal, GetGlobal, BindHost };
enum class GlobalRead : uint8_t { Variant, Index, Scalar };
struct Request {
    Action action;
    const char* code = nullptr;
    const char* name = nullptr;
    const Value* arguments = nullptr;
    int argument_count = 0;
    int result_count = 0;
    int reference = 0;
    Rml::Variant* variant = nullptr;
    GlobalRead global_read = GlobalRead::Variant;
    int index = 0;
    int64_t* global_length = nullptr;
    void* destination = nullptr;
    int (*write)(void*, int, const Value*) = nullptr;
    bool complete = false;
    void* host_binding = nullptr;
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

inline void clear_chunk_registry(lua_State* state) noexcept {
    if (!state || !lua_checkstack(state, 2) || !push_registry(state, false)) return;
    lua_pop(state, 1);
    // Removing an existing raw entry does not allocate or dispatch Lua call hooks.
    lua_pushlightuserdata(state, &chunk_registry_key);
    lua_pushnil(state);
    lua_rawset(state, LUA_REGISTRYINDEX);
}

inline bool erase_chunk_reference(lua_State* state, int table, int reference) {
    lua_rawgeti(state, table, reference);
    const bool live = lua_isfunction(state, -1);
    lua_pop(state, 1);
    if (!live) return false;
    // Removing an existing slot commits in one raw write. A Lua reference
    // free-list update would write both the slot and the list head.
    lua_pushnil(state);
    lua_rawseti(state, table, reference);
    return true;
}

inline void discard_chunk_reference(lua_State* state, int reference) noexcept {
    if (reference <= 0 || !state || !lua_checkstack(state, 2) || !push_registry(state, false)) return;
    erase_chunk_reference(state, lua_gettop(state), reference);
    lua_pop(state, 1);
}

inline bool push_value(lua_State* state, const Value& value) {
    switch (value.kind) {
    case Nil: lua_pushnil(state); return true;
    case Boolean: lua_pushboolean(state, value.integer != 0); return true;
    case Number: lua_pushnumber(state, value.number); return true;
    case String: lua_pushlstring(state, value.text, value.length); return true;
    case IntegerVector2: {
        int32_t xy[2];
        if (!value.text || value.length != sizeof(xy)) return false;
        std::memcpy(xy, value.text, sizeof(xy));
        return push_owned_value(state, Rml::Vector2i(xy[0], xy[1]));
    }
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

inline bool read_scalar(lua_State* state, int index, Value& value) {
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

// Keep component bytes alive through the synchronous managed callback without
// exposing the userdata storage or depending on the C++ value layout.
struct ValueComponents {
    char bytes[4 * sizeof(float)];

    template <typename T, size_t N>
    void copy(Value& wire, Kind kind, const T (&channels)[N]) {
        static_assert(sizeof(channels) <= sizeof(bytes));
        std::memcpy(bytes, channels, sizeof(channels));
        wire.kind = kind;
        wire.text = bytes;
        wire.length = sizeof(channels);
    }
};

inline bool read_owned_components(lua_State* state, int index, Value& wire, ValueComponents& storage) {
    if (lua_type(state, index) != LUA_TUSERDATA) return false;
    if (auto* slot = test_owned_value<Rml::Vector2f>(state, index)) {
        const auto& v = slot->value;
        const float channels[] = {v.x, v.y};
        storage.copy(wire, Vector2, channels);
    } else if (auto* slot = test_owned_value<Rml::Vector2i>(state, index)) {
        const auto& v = slot->value;
        const int32_t channels[] = {v.x, v.y};
        storage.copy(wire, IntegerVector2, channels);
    } else if (auto* slot = test_owned_value<Rml::Colourb>(state, index)) {
        const auto& c = slot->value;
        const Rml::byte channels[] = {c.red, c.green, c.blue, c.alpha};
        storage.copy(wire, Color, channels);
    } else if (auto* slot = test_owned_value<Rml::Colourf>(state, index)) {
        const auto& c = slot->value;
        const float channels[] = {c.red, c.green, c.blue, c.alpha};
        storage.copy(wire, ColorF, channels);
    } else {
        return false;
    }
    return true;
}

inline bool read_transfer_value(lua_State* state, int index, Value& wire, ValueComponents& storage) {
    return read_scalar(state, index, wire) || read_owned_components(state, index, wire, storage);
}

inline bool make_variant(const Value& value, Rml::Variant& variant) {
    switch (value.kind) {
    case Nil: return true;
    case Boolean: variant = value.integer != 0; return true;
    case Number: variant = value.number; return true;
    // The managed component span is borrowed only until this copy.
    case Vector2: {
        float xy[2];
        if (!value.text || value.length != sizeof(xy)) return false;
        std::memcpy(xy, value.text, sizeof(xy));
        variant = Rml::Vector2f(xy[0], xy[1]);
        return true;
    }
    case Color: {
        Rml::byte rgba[4];
        if (!value.text || value.length != sizeof(rgba)) return false;
        std::memcpy(rgba, value.text, sizeof(rgba));
        variant = Rml::Colourb(rgba[0], rgba[1], rgba[2], rgba[3]);
        return true;
    }
    case ColorF: {
        float rgba[4];
        if (!value.text || value.length != sizeof(rgba)) return false;
        std::memcpy(rgba, value.text, sizeof(rgba));
        variant = Rml::Colourf(rgba[0], rgba[1], rgba[2], rgba[3]);
        return true;
    }
    case String:
        if (!value.text) return false;
        variant = Rml::String(value.text, value.length);
        return true;
    case Integer:
        if (value.integer < (std::numeric_limits<lua_Integer>::min)() ||
            value.integer > (std::numeric_limits<lua_Integer>::max)()) return false;
#if LUA_VERSION_NUM < 503
        if (value.integer < -9007199254740992LL || value.integer > 9007199254740992LL) return false;
#endif
        variant = value.integer;
        return true;
    default: return false;
    }
}

// Owned value slots are shared with the guarded binding constructors (lua_owned_values.hpp).

inline bool push_variant(lua_State* state, const Rml::Variant& value) {
    switch (value.GetType()) {
    case Rml::Variant::VECTOR2: return push_owned_value(state, value.GetReference<Rml::Vector2f>());
    case Rml::Variant::COLOURB: return push_owned_value(state, value.GetReference<Rml::Colourb>());
    case Rml::Variant::COLOURF: return push_owned_value(state, value.GetReference<Rml::Colourf>());
    default: Rml::Lua::PushVariant(state, &value); return true;
    }
}

inline bool push_managed_value(lua_State* state, const Value& value, Rml::Variant& scratch) {
    if (value.kind != Vector2 && value.kind != Color && value.kind != ColorF)
        return push_value(state, value);
    try {
        return make_variant(value, scratch) && push_variant(state, scratch);
    } catch (const std::bad_alloc&) { return false; }
}

inline int access_global(lua_State* state, Request& request) {
#if LUA_VERSION_NUM == 501
    lua_pushvalue(state, LUA_GLOBALSINDEX);
#else
    lua_pushglobaltable(state);
#endif
    lua_pushstring(state, request.name);
    if (request.action == Action::SetGlobal) {
        if (request.arguments) {
            // The core Variant only stores floating-point vectors.
            if (!push_value(state, *request.arguments)) return 0;
        } else if (request.variant) {
            try {
                if (!push_variant(state, *request.variant)) return 0;
            } catch (const std::bad_alloc&) { return 0; }
        } else Rml::Lua::PushIndex(state, request.index);
        lua_rawset(state, -3);
        request.complete = true;
        return 0;
    }

    lua_rawget(state, -2);
    if (request.action == Action::CaptureGlobal) {
        for (int i = 0; i < request.argument_count; ++i) {
            const auto& member = request.arguments[i];
            if (!lua_istable(state, -1) || member.kind != String || !member.text) return 0;
            lua_pushlstring(state, member.text, member.length);
            lua_rawget(state, -2);
            lua_remove(state, -2);
        }
        if (!lua_isfunction(state, -1)) return 0;
        push_registry(state, true);
        lua_pushvalue(state, -2);
        request.reference = luaL_ref(state, -2);
        request.complete = true;
        return 0;
    }
    if (request.global_length) {
#if LUA_VERSION_NUM < 502
        const int index = Rml::Lua::lua_absindex(state, -1);
        *request.global_length = static_cast<int64_t>(Rml::Lua::luaL_len(state, index));
#else
        const int index = lua_absindex(state, -1);
        *request.global_length = static_cast<int64_t>(luaL_len(state, index));
#endif
        request.complete = true;
        return 0;
    }
    Value snapshot;
    ValueComponents components;
    if (request.global_read == GlobalRead::Scalar) {
        if (!read_scalar(state, -1, snapshot))
            return luaL_error(state, "Expected a scalar Lua global.");
    } else if (request.global_read == GlobalRead::Index) {
        if (lua_type(state, -1) != LUA_TNUMBER)
            return luaL_error(state, "Expected a numeric Lua index.");
        const double number = lua_tonumber(state, -1);
        if (!std::isfinite(number) || std::trunc(number) != number ||
            number < 0 || number > (std::numeric_limits<int>::max)())
            return luaL_error(state, "The Lua index is outside the supported integer range.");
        snapshot.kind = Index;
        snapshot.integer = Rml::Lua::GetIndex(state, -1);
    } else if (!read_owned_components(state, -1, snapshot, components)) {
        if (lua_type(state, -1) == LUA_TLIGHTUSERDATA)
            return luaL_error(state, "A native pointer cannot be copied to a managed Lua variant.");
        // The Variant is owned by the native entry point, beyond the protected frame.
        bool converted = false;
        try {
            Rml::Lua::GetVariant(state, -1, request.variant);
            converted = true;
        } catch (...) {}
        if (!converted) return luaL_error(state, "Could not copy the Lua variant.");
        switch (request.variant->GetType()) {
        case Rml::Variant::BOOL:
            snapshot.kind = Boolean;
            snapshot.integer = request.variant->GetReference<bool>();
            break;
        case Rml::Variant::DOUBLE:
            snapshot.kind = Number;
            snapshot.number = request.variant->GetReference<double>();
            break;
        case Rml::Variant::STRING: {
            const auto& text = request.variant->GetReference<Rml::String>();
            snapshot.kind = String;
            snapshot.text = text.data();
            snapshot.length = text.size();
            break;
        }
        default: break;
        }
    }
    request.complete = request.write(request.destination, 0, &snapshot) != 0;
    return 0;
}

#include "lua_host_object.hpp"

// Only trivial local objects live in the protected C trampoline. Lua errors may longjmp out of it.
inline int dispatch(lua_State* state) {
    auto& request = *static_cast<Request*>(lua_touserdata(state, 1));
    if (request.action == Action::BindHost) {
        bind_host_object(state, request.host_binding);
        request.complete = true;
        return 0;
    }
    if (request.action == Action::SetGlobal || request.action == Action::GetGlobal || request.action == Action::CaptureGlobal)
        return access_global(state, request);
    if (request.action == Action::Compile) {
        push_registry(state, true);
        if (luaL_loadbuffer(state, request.code, std::strlen(request.code), request.name) != 0) return lua_error(state);
        request.reference = luaL_ref(state, 2);
        request.complete = true;
        return 0;
    }
    if (!push_registry(state, false)) return luaL_error(state, "The compiled Lua chunk no longer exists.");
    if (request.action == Action::Release) {
        request.complete = erase_chunk_reference(state, 2, request.reference);
        return 0;
    }
    // Reserve room for the function or for a userdata metatable during result decoding.
    if (!lua_checkstack(state, (std::max)(request.argument_count, request.result_count) + 1))
        return luaL_error(state, "The Lua call exceeds the available stack capacity.");
    lua_rawgeti(state, 2, request.reference);
    if (!lua_isfunction(state, -1)) return luaL_error(state, "The compiled Lua chunk no longer exists.");
    for (int i = 0; i < request.argument_count; ++i) {
        const auto& argument = request.arguments[i];
        if (argument.kind == FunctionReference) {
            // Stack slot 2 holds this interpreter's private chunk registry. Push the original
            // closure as one argument without creating or transferring another registry reference.
            if (argument.integer <= 0 || argument.integer > (std::numeric_limits<int>::max)())
                return luaL_error(state, "Invalid Lua function argument.");
            lua_rawgeti(state, 2, static_cast<int>(argument.integer));
            if (!lua_isfunction(state, -1)) return luaL_error(state, "The Lua function argument no longer exists.");
        } else if (!push_managed_value(state, argument, *request.variant))
            return luaL_error(state, "The Lua argument is not representable by this interpreter.");
    }
    lua_call(state, request.argument_count, request.result_count); // Protected by the outer call in run().
    for (int i = 0; i < request.result_count; ++i) {
        Value snapshot;
        ValueComponents components;
        if (!read_transfer_value(state, i + 3, snapshot, components))
            return luaL_error(state, "Expected a scalar or an owned RmlUi vector or color result.");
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

inline int create_chunk_reference(lua_State* state, Request& request) noexcept {
    try {
        if (run(state, request)) return request.reference;
    } catch (...) {}
    // A return hook can fail after luaL_ref succeeds. run restored the stack
    // with room for this raw rollback, which performs no further Lua calls.
    discard_chunk_reference(state, request.reference);
    return 0;
}

class ChunkRegistryPlugin final : public Rml::Plugin {
    int GetEventClasses() override { return EVT_BASIC; }
    void OnInitialise() override {
        auto* state = Rml::Lua::Interpreter::GetLuaState();
        set_data_model_interpreter(state, true);
        set_lua_tag_registry_active(state, true);
    }
    void OnContextCreate(Rml::Context* context) override {
        track_created_context(context);
    }
    void OnContextDestroy(Rml::Context* context) override {
        forget_context(context);
    }
    void OnShutdown() noexcept override {
        auto* state = Rml::Lua::Interpreter::GetLuaState();
        // The native Lua plugin closes its owned VM after this callback returns.
        set_data_model_interpreter(state, false);
        clear_context_generations();
        shutdown_element_owners(state);
        shutdown_lua_tags(state);
        set_lua_tag_registry_active(state, false);
        shutdown_host_objects();
        clear_chunk_registry(state);
    }
};

inline int register_host_object(const char* name, int64_t id, HostInvoke invoke, HostFree free_result, bool reference_equality,
    bool factory = false) noexcept {
    if (!name || !*name || id <= 0 || !invoke || !free_result) return 0;
    auto* state = Rml::Lua::Interpreter::GetLuaState();
    // Reserve room for raw rollback after the protected call restores the original stack.
    // As with run's preflight, Lua 5.1 can raise if allocating this stack space fails.
    if (!state || !lua_checkstack(state, 8)) return 0;
    HostBinding binding{name, id, invoke, free_result, reference_equality, factory};
    Request request{Action::BindHost};
    request.host_binding = &binding;
    bool registered = false;
    try { registered = run(state, request); } catch (...) {}
    finish_host_publication(state, binding, registered);
    return registered;
}

inline ChunkRegistryPlugin registry_plugin;
} // namespace sharp_lua

extern "C" SHARP_EXPORT int rmlui_lua_bind_object(const char* name, int64_t id, sharp_lua::HostInvoke invoke,
    sharp_lua::HostFree free_result) noexcept {
    return sharp_lua::register_host_object(name, id, invoke, free_result, false);
}

extern "C" SHARP_EXPORT int rmlui_lua_bind_object_with_reference_equality(const char* name, int64_t id, sharp_lua::HostInvoke invoke,
    sharp_lua::HostFree free_result) noexcept {
    return sharp_lua::register_host_object(name, id, invoke, free_result, true);
}

extern "C" SHARP_EXPORT int rmlui_lua_bind_object_with_results(const char* name, int64_t id, int reference_equality,
    sharp_lua::HostInvoke invoke, sharp_lua::HostFree free_result) noexcept {
    return sharp_lua::register_host_object(name, id, invoke, free_result, reference_equality != 0);
}

extern "C" SHARP_EXPORT int rmlui_lua_bind_factory(const char* name, int64_t id, int reference_equality,
    sharp_lua::HostInvoke invoke, sharp_lua::HostFree free_result) noexcept {
    return sharp_lua::register_host_object(name, id, invoke, free_result, reference_equality != 0, true);
}

extern "C" SHARP_EXPORT int rmlui_lua_compile_chunk(const char* code, const char* name) noexcept {
    try {
        if (!code || !name || static_cast<unsigned char>(*code) == 0x1b) return 0; // Text chunks only.
        sharp_lua::Request request{sharp_lua::Action::Compile};
        request.code = code;
        request.name = name;
        return sharp_lua::create_chunk_reference(Rml::Lua::Interpreter::GetLuaState(), request);
    } catch (...) { return 0; }
}

extern "C" SHARP_EXPORT int rmlui_lua_capture_global_function(const char* name) noexcept {
    try {
        if (!name) return 0;
        sharp_lua::Request request{sharp_lua::Action::CaptureGlobal};
        request.name = name;
        return sharp_lua::create_chunk_reference(Rml::Lua::Interpreter::GetLuaState(), request);
    } catch (...) { return 0; }
}

extern "C" SHARP_EXPORT int rmlui_lua_capture_table_function(const char* name, const sharp_lua::Value* members,
    int member_count) noexcept {
    if (!name || !members || member_count <= 0) return 0;
    sharp_lua::Request request{sharp_lua::Action::CaptureGlobal};
    request.name = name;
    request.arguments = members;
    request.argument_count = member_count;
    return sharp_lua::create_chunk_reference(Rml::Lua::Interpreter::GetLuaState(), request);
}

extern "C" SHARP_EXPORT int rmlui_lua_call_chunk(int reference, const sharp_lua::Value* arguments, int argument_count,
    int result_count, void* destination, int (*write)(void*, int, const sharp_lua::Value*)) noexcept {
    try {
        if (reference <= 0 || argument_count < 0 || argument_count == (std::numeric_limits<int>::max)() ||
            result_count < 0 || result_count > sharp_lua::max_result_count || (!arguments && argument_count) || (!write && result_count)) return 0;
        // Keep the reusable Variant outside the protected Lua frame. Each push
        // transfers a separate copy to its userdata before this value is reused.
        Rml::Variant scratch;
        sharp_lua::Request request{sharp_lua::Action::Invoke};
        request.variant = &scratch;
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
    if (reference <= 0) return 0;
    sharp_lua::Request request{sharp_lua::Action::Release};
    request.reference = reference;
    try {
        if (sharp_lua::run(Rml::Lua::Interpreter::GetLuaState(), request)) return 1;
    } catch (...) {}
    // A hook can fail after deletion. Report the error and the committed release.
    return request.complete ? 2 : 0;
}

extern "C" SHARP_EXPORT void rmlui_lua_discard_chunk(int reference) noexcept {
    sharp_lua::discard_chunk_reference(Rml::Lua::Interpreter::GetLuaState(), reference);
}

extern "C" SHARP_EXPORT int rmlui_lua_set_global(const char* name, const sharp_lua::Value* value) noexcept {
    try {
        if (!name || !*name || !value) return 0;
        Rml::Variant variant;
        sharp_lua::Request request{sharp_lua::Action::SetGlobal};
        request.name = name;
        if (value->kind == sharp_lua::Index) {
            if (value->integer < -1 || value->integer >= (std::numeric_limits<int>::max)()) return 0;
            request.index = static_cast<int>(value->integer);
        } else if (value->kind == sharp_lua::IntegerVector2) {
            request.arguments = value;
        } else {
            if (!sharp_lua::make_variant(*value, variant)) return 0;
            request.variant = &variant;
        }
        return sharp_lua::run(Rml::Lua::Interpreter::GetLuaState(), request);
    } catch (...) { return 0; }
}

extern "C" SHARP_EXPORT int rmlui_lua_get_global(const char* name, uint8_t mode, void* destination,
    int (*write)(void*, int, const sharp_lua::Value*)) noexcept {
    try {
        if (!name || !*name || !write || mode > static_cast<uint8_t>(sharp_lua::GlobalRead::Scalar)) return 0;
        Rml::Variant variant;
        sharp_lua::Request request{sharp_lua::Action::GetGlobal};
        request.name = name;
        request.global_read = static_cast<sharp_lua::GlobalRead>(mode);
        request.variant = &variant;
        request.destination = destination;
        request.write = write;
        return sharp_lua::run(Rml::Lua::Interpreter::GetLuaState(), request);
    } catch (...) { return 0; }
}

extern "C" SHARP_EXPORT int rmlui_lua_get_global_length(const char* name, int64_t* length) noexcept {
    try {
        if (!name || !*name || !length) return 0;
        sharp_lua::Request request{sharp_lua::Action::GetGlobal};
        request.name = name;
        request.global_length = length;
        return sharp_lua::run(Rml::Lua::Interpreter::GetLuaState(), request);
    } catch (...) { return 0; }
}
