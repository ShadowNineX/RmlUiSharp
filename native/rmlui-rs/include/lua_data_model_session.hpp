#pragma once

#include "data_variable_write.hpp"
#include <RmlUi/Lua/IncludeLua.h>

namespace sharp_lua {

sharp::DataVariableWriteResult write_data_variable(Rml::Context& context, Rml::DataVariable& variable,
                                                   const Rml::Variant* value) noexcept;
sharp::DataVariableWriteResult write_data_variable_path(Rml::Context& context, Rml::DataVariable& variable,
    const Rml::Variant* path, size_t size, const Rml::Variant* value) noexcept;
sharp::DataVariableInspectionResult inspect_data_variable(Rml::Context& context, Rml::DataVariable& variable,
    const Rml::Variant* path, size_t size, sharp::DataVariableInspection operation, Rml::Variant& value) noexcept;

sharp::DataVariableInspectionResult materialize_data_variable_path(Rml::Context& context, Rml::DataVariable& variable,
    const Rml::Variant* path, size_t size) noexcept;

// The owning interpreter is stored in this VM's registry, which its coroutines share.
inline void* data_model_registry_key() {
    static char key;
    return &key;
}

inline void set_data_model_interpreter(lua_State* state, bool active) {
    if (!state) return;
    lua_pushlightuserdata(state, data_model_registry_key());
    if (active) lua_pushlightuserdata(state, state);
    else lua_pushnil(state);
    lua_rawset(state, LUA_REGISTRYINDEX);
}

inline lua_State* active_data_model_interpreter(lua_State* caller) {
    lua_pushlightuserdata(caller, data_model_registry_key());
    lua_rawget(caller, LUA_REGISTRYINDEX);
    auto* active = static_cast<lua_State*>(lua_touserdata(caller, -1));
    lua_pop(caller, 1);
    return active;
}

} // namespace sharp_lua
