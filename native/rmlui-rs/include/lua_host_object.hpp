#pragma once

// Included inside sharp_lua after the wire conversion helpers.
enum class HostOperation { Read, Write, Call, Collect, Shutdown, Compare, CallMany };
using HostInvoke = int (*)(int64_t, HostOperation, const char*, size_t, const Value*, int, Value*);
using HostFree = void (*)(const char*);

struct HostEmission {
    const Value* values;
    int count;
    Rml::Variant scratch;
};

inline thread_local HostInvoke host_invoke = nullptr;
inline thread_local HostFree host_free = nullptr;
inline thread_local HostEmission* host_result = nullptr;
inline char host_object_meta_key;
inline char host_reference_meta_key;
constexpr uint64_t host_object_tag = UINT64_C(0xb875ad16cc43b7b9);
constexpr int host_argument_limit = 32;
constexpr int host_result_limit = 32;

struct HostObject {
    // Pinned LuaType<T>::check reads the first machine word of foreign userdata.
    // Keep that slot null so native method dispatch rejects a managed receiver.
    void* native_object;
    uint64_t tag;
    int64_t id;
};

struct HostBinding {
    const char* name;
    int64_t id;
    HostInvoke invoke;
    HostFree free_result;
    bool reference_equality;
};

inline void push_host_metatable(lua_State* state, bool reference_equality) {
    lua_pushlightuserdata(state, reference_equality ? &host_reference_meta_key : &host_object_meta_key);
    lua_rawget(state, LUA_REGISTRYINDEX);
}

inline int64_t get_host_object(lua_State* state, int index, bool require_reference_equality = false) {
    if (lua_type(state, index) != LUA_TUSERDATA) return 0;
#if LUA_VERSION_NUM == 501
    if (lua_objlen(state, index) != sizeof(HostObject)) return 0;
#else
    if (lua_rawlen(state, index) != sizeof(HostObject)) return 0;
#endif
    if (!lua_getmetatable(state, index)) return 0;
    push_host_metatable(state, require_reference_equality);
    if (!require_reference_equality && !lua_rawequal(state, -1, -2)) {
        lua_pop(state, 1);
        push_host_metatable(state, true);
    }
    const bool matches = lua_rawequal(state, -1, -2) != 0;
    lua_pop(state, 2);
    if (!matches) return 0;
    HostObject object;
    std::memcpy(&object, lua_touserdata(state, index), sizeof(object));
    return object.tag == host_object_tag && object.id > 0 ? object.id : 0;
}

inline int compare_host_objects(lua_State* state) {
    // Newer interpreters may select __eq from either operand. Require both views to opt in.
    const auto left = get_host_object(state, 1, true);
    const auto right = get_host_object(state, 2, true);
    Value peer;
    peer.kind = Integer;
    peer.integer = right;
    const bool equal = left && right && host_invoke &&
        host_invoke(left, HostOperation::Compare, nullptr, 0, &peer, 1, nullptr) == 1;
    lua_pushboolean(state, equal);
    return 1;
}

inline int emit_host_values(lua_State* state) {
    auto* emission = host_result;
    host_result = nullptr;
    if (!emission || !lua_checkstack(state, emission->count + LUA_MINSTACK))
        return luaL_error(state, "The managed Lua results are unavailable.");
    for (int i = 0; i < emission->count; ++i)
        if (!push_managed_value(state, emission->values[i], emission->scratch))
            return luaL_error(state, "The managed result cannot be represented in this Lua runtime.");
    return emission->count;
}

template <int ResultCapacity = 1>
inline int call_host(lua_State* state, int64_t id, HostOperation operation, int name_index, int first_argument) {
    const int count = lua_gettop(state) - first_argument + 1;
    size_t name_length = 0;
    const char* name = lua_tolstring(state, name_index, &name_length);
    const auto release_result = host_free;
    if (!host_invoke || !release_result || !name || count < 0 || count > host_argument_limit ||
        !lua_checkstack(state, ResultCapacity + 4))
        return luaL_error(state, "Invalid managed object call.");
    Value arguments[host_argument_limit];
    ValueComponents components[host_argument_limit];
    for (int i = 0; i < count; ++i)
        if (!read_transfer_value(state, first_argument + i, arguments[i], components[i]))
            return luaL_error(state, "Expected a scalar or an owned RmlUi vector or color.");

    // Load the result emitter before calling managed code. lua_pcall protects all
    // potentially allocating Lua operations until the managed result has been freed.
    // The checked receiver in slot 1 carries the emitter for its own binding mode.
    if (!lua_getmetatable(state, 1)) return luaL_error(state, "The managed Lua object is unavailable.");
    lua_rawgeti(state, -1, 1);
    if (lua_tocfunction(state, -1) != emit_host_values)
        return luaL_error(state, "The managed Lua result emitter is unavailable.");
    Value results[ResultCapacity];
    const int outcome = host_invoke(id, operation, name, name_length, arguments, count, results);
    // CallMany encodes success as one plus the result count, so zero results and a member miss remain distinct.
    const bool multiple = operation == HostOperation::CallMany;
    const int result_count = multiple && outcome > 0 ? outcome - 1 : 1;
    const bool success = multiple ? outcome > 0 && result_count <= ResultCapacity : outcome == 1;
    int error = LUA_OK;
    if (success) {
        // Keep the Variant outside the protected emitter. Destroy it and release
        // the managed bytes before lua_error can jump out of this callback.
        HostEmission emission{results, result_count, {}};
        auto* previous = host_result;
        host_result = &emission;
        error = lua_pcall(state, 0, result_count, 0);
        host_result = previous;
    }
    for (const auto& result : results)
        if (result.text) release_result(result.text);
    if (success) {
        if (error != 0) return lua_error(state);
        return operation == HostOperation::Write ? 0 : result_count;
    }

    lua_pop(state, 2);
    if (outcome == -2)
        return luaL_error(state, "Managed Lua methods and setters accept only scalar values.");
    if (outcome < 0 || operation != HostOperation::Read)
        return luaL_error(state, "Managed Lua object operation failed.");
    if (outcome == 2 || outcome == 3) {
        lua_pushvalue(state, 1);
        lua_pushvalue(state, 2);
        lua_pushboolean(state, outcome == 3);
        lua_pushcclosure(state, [](lua_State* call) -> int {
            const int receiver = lua_upvalueindex(1);
            const auto target = get_host_object(call, receiver);
            if (!target || !lua_rawequal(call, 1, receiver))
                return luaL_error(call, "Use method syntax with a live managed Lua object.");
            if (lua_toboolean(call, lua_upvalueindex(3)))
                return call_host<host_result_limit>(call, target, HostOperation::CallMany, lua_upvalueindex(2), 2);
            return call_host(call, target, HostOperation::Call, lua_upvalueindex(2), 2);
        }, 3);
    } else {
        lua_pushnil(state);
    }
    return 1;
}

inline void ensure_host_metatable(lua_State* state, bool reference_equality) {
    push_host_metatable(state, reference_equality);
    if (lua_istable(state, -1)) return;
    lua_pop(state, 1);
    lua_newtable(state);
    lua_pushliteral(state, "RmlUiSharp managed object");
    lua_setfield(state, -2, "__metatable");
    lua_pushcfunction(state, emit_host_values);
    lua_rawseti(state, -2, 1);
    if (reference_equality) {
        // Lua 5.1, 5.2 and LuaJIT require the same handler for both operands.
        lua_pushcfunction(state, compare_host_objects);
        lua_setfield(state, -2, "__eq");
    }
    lua_pushcfunction(state, [](lua_State* index) -> int {
        const auto target = get_host_object(index, 1);
        if (!target) return luaL_error(index, "The managed Lua object is unavailable.");
        if (lua_type(index, 2) != LUA_TSTRING) {
            lua_pushnil(index);
            return 1;
        }
        return call_host(index, target, HostOperation::Read, 2, 3);
    });
    lua_setfield(state, -2, "__index");
    lua_pushcfunction(state, [](lua_State* index) -> int {
        const auto target = get_host_object(index, 1);
        if (!target || lua_type(index, 2) != LUA_TSTRING)
            return luaL_error(index, "Managed Lua properties require a live object and a string name.");
        return call_host(index, target, HostOperation::Write, 2, 3);
    });
    lua_setfield(state, -2, "__newindex");
    lua_pushcfunction(state, [](lua_State* index) -> int {
        lua_pushliteral(index, "RmlUiSharp managed object");
        return 1;
    });
    lua_setfield(state, -2, "__tostring");
    lua_pushcfunction(state, [](lua_State* index) -> int {
        if (const auto id = get_host_object(index, 1)) {
            const HostObject cleared{};
            std::memcpy(lua_touserdata(index, 1), &cleared, sizeof(cleared));
            if (host_invoke) host_invoke(id, HostOperation::Collect, nullptr, 0, nullptr, 0, nullptr);
        }
        return 0;
    });
    lua_setfield(state, -2, "__gc");
    lua_pushlightuserdata(state, reference_equality ? &host_reference_meta_key : &host_object_meta_key);
    lua_pushvalue(state, -2);
    lua_rawset(state, LUA_REGISTRYINDEX);
}

inline int bind_host_object(lua_State* state, void* payload) {
    const auto& binding = *static_cast<const HostBinding*>(payload);
    ensure_host_metatable(state, binding.reference_equality);
#if LUA_VERSION_NUM == 501
    lua_pushvalue(state, LUA_GLOBALSINDEX);
#else
    lua_pushglobaltable(state);
#endif
    lua_pushstring(state, binding.name);
    auto* object = lua_newuserdata(state, sizeof(HostObject));
    const HostObject empty{};
    std::memcpy(object, &empty, sizeof(empty));
    lua_pushvalue(state, 2); // Protected argument occupies slot 1.
    lua_setmetatable(state, -2);
    lua_rawset(state, -3);
    host_invoke = binding.invoke;
    host_free = binding.free_result;
    const HostObject registered{nullptr, host_object_tag, binding.id};
    std::memcpy(object, &registered, sizeof(registered));
    return 0;
}

inline void shutdown_host_objects() noexcept {
    if (host_invoke) {
        host_invoke(0, HostOperation::Shutdown, nullptr, 0, nullptr, 0, nullptr);
        host_invoke = nullptr;
        host_free = nullptr;
    }
}
