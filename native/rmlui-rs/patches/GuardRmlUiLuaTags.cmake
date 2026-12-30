# Keep Lua tag instancer registration and callback lifetime coherent across shutdown.
function(sharp_guard_rmlui_core_lua_tags core output)
    sharp_read_pinned_rmlui_source("${core}/Factory.cpp"
        "45d38ab60bfee8e23f59655b2d9674880abeaf391d42e7e16637e09af60f0000" binding)
    string(REPLACE [=[#include "../../Include/RmlUi/Core/Factory.h"]=] [=[#include "../../Include/RmlUi/Core/Factory.h"
#include "lua_tag_factory.hpp"]=] binding "${binding}")
    string(REPLACE [=[void Factory::RegisterElementInstancer(const String& name, ElementInstancer* instancer)]=] [=[namespace SharpLuaTags {

Slot GetExactSlot(const String& name) noexcept
{
	const auto found = factory_data->element_instancers.find(name);
	if (found == factory_data->element_instancers.end())
		return {};
	return {found->second, true};
}

void RestoreExactSlot(const String& name, ElementInstancer* expected, Slot previous) noexcept
{
	const auto found = factory_data->element_instancers.find(name);
	if (found == factory_data->element_instancers.end() || found->second != expected)
		return;
	if (previous.present)
		found->second = previous.instancer;
	else
		factory_data->element_instancers.erase(found);
}

} // namespace SharpLuaTags

void Factory::RegisterElementInstancer(const String& name, ElementInstancer* instancer)]=] binding "${binding}")
    sharp_guard_rmlui_document_factory(binding)
    sharp_write_guarded_rmlui_source("${output}/Factory.cpp" "${binding}"
        "9c8b03ac918443625f5ddde05c36d0179253e4ddc46d6e777bfc8589984abcd2")
endfunction()

function(sharp_guard_rmlui_lua_tags lua baseline ownership output)
    sharp_read_pinned_rmlui_source("${baseline}/RmlUi.cpp"
        "e9d2fbfef4d3d7fa4a2fdc636be4e1c084ef2a9cb5f207411aa53e2bc52ad05e" binding)
    string(REPLACE [=[#include "RmlUi.h"]=] [=[#include "RmlUi.h"
#include "lua_registered_tags.hpp"]=] binding "${binding}")
    string(REPLACE [=[	const char* tag = luaL_checkstring(L, 1);
	LuaElementInstancer* lei = (LuaElementInstancer*)LuaType<ElementInstancer>::check(L, 2);
	RMLUI_CHECK_OBJ(lei);
	Factory::RegisterElementInstancer(tag, lei);
	return 0;]=] [=[	return sharp_lua::register_lua_tag(L);]=] binding "${binding}")
    string(REPLACE [=[	Vector2i* dimensions = LuaType<Vector2i>::check(L, 2);
	Context* new_context = CreateContext(name, *dimensions);
	if (new_context == nullptr || dimensions == nullptr)]=] [=[	Vector2i* dimensions = LuaType<Vector2i>::check(L, 2);
	RMLUI_CHECK_OBJ(dimensions);
	Context* new_context = CreateContext(name, *dimensions);
	if (new_context == nullptr)]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/RmlUi.cpp" "${binding}"
        "ec52f846866fd4b3cc45dafaa1ec3c7c16b7502d017cafc2caded4c16208fe32")

    sharp_read_pinned_rmlui_source("${lua}/ElementInstancer.cpp"
        "b0c4f098daac93bb96ad25adef778ffd8e10f2d5b91ce20a4e262f3602bafb37" binding)
    string(REPLACE [=[#include "ElementInstancer.h"]=] [=[#include "ElementInstancer.h"
#include "lua_registered_tags.hpp"]=] binding "${binding}")
    string(REPLACE [=[	lua_pushcfunction(L, ElementInstancernew);
	lua_setfield(L, metatable_index - 1, "new");]=] [=[	lua_pushcfunction(L, ElementInstancernew);
	lua_setfield(L, metatable_index - 1, "new");
	lua_pushcfunction(L, sharp_lua::collect_lua_tag_instancer);
	lua_setfield(L, metatable_index, "__gc");]=] binding "${binding}")
    string(REPLACE [=[	LuaElementInstancer* lei = new LuaElementInstancer(L);
	LuaType<ElementInstancer>::push(L, lei, true);
	return 1;]=] [=[	if (!sharp_lua::active_data_model_interpreter(L))
		return luaL_error(L, "RmlUi Lua interpreter is no longer active");
	if (lua_gettop(L) == 0)
		lua_pushnil(L);

	luaL_getmetatable(L, "ElementInstancer");
	const int metatable = lua_gettop(L);
	auto** owner = static_cast<ElementInstancer**>(lua_newuserdata(L, sizeof(ElementInstancer*)));
	*owner = nullptr;
	lua_pushvalue(L, metatable);
	lua_setmetatable(L, -2);
	lua_remove(L, metatable);

	LuaElementInstancer* instancer = nullptr;
	try {
		instancer = new LuaElementInstancer(L);
	} catch (...) {}
	if (!instancer)
		return luaL_error(L, "Could not create an RmlUi element instancer");

	*owner = instancer;
	if (lua_type(L, 1) == LUA_TFUNCTION) {
		lua_pushvalue(L, 1);
		instancer->ref_InstanceElement = luaL_ref(L, LUA_REGISTRYINDEX);
	}
	return 1;]=] binding "${binding}")
    string(REPLACE [=[	LuaElementInstancer* lei = (LuaElementInstancer*)LuaType<ElementInstancer>::check(L, 1);
	RMLUI_CHECK_OBJ(lei);

	if (lua_type(L, 2) != LUA_TFUNCTION)
	{
		Log::Message(Log::LT_ERROR, "The argument to ElementInstancer.InstanceElement must be a function. You passed in a %s.", luaL_typename(L, 2));
		return 0;
	}
	lei->PushFunctionsTable(L); // top of the stack is now ELEMENTINSTANCERFUNCTIONS table
	lua_pushvalue(L, 2);        // copy of the function
	lei->ref_InstanceElement = luaL_ref(L, -2);
	lua_pop(L, 1);              // pop the ELEMENTINSTANCERFUNCTIONS table
	return 0;]=] [=[	if (!sharp_lua::active_data_model_interpreter(L))
		return luaL_error(L, "RmlUi Lua interpreter is no longer active");
	auto** owner = sharp_lua::lua_tag_instancer_storage(L, 1);
	if (!owner || !*owner)
		return luaL_argerror(L, 1, "expected a live ElementInstancer");
	luaL_checktype(L, 2, LUA_TFUNCTION);

	lua_pushvalue(L, 2);
	const int reference = luaL_ref(L, LUA_REGISTRYINDEX);
	if (!*owner) {
		luaL_unref(L, LUA_REGISTRYINDEX, reference);
		return luaL_error(L, "RmlUi ElementInstancer has ended");
	}
	auto& instancer = static_cast<LuaElementInstancer&>(**owner);
	const int previous = std::exchange(instancer.ref_InstanceElement, reference);
	if (previous != LUA_NOREF && previous != LUA_REFNIL)
		luaL_unref(L, LUA_REGISTRYINDEX, previous);
	return 0;]=] binding "${binding}")
    string(REPLACE [=[} // namespace Lua
} // namespace Rml]=] [=[} // namespace Lua
} // namespace Rml

void sharp_lua::release_lua_tag_callback(lua_State* state, Rml::ElementInstancer& instancer) noexcept
{
	auto& lua_instancer = static_cast<Rml::Lua::LuaElementInstancer&>(instancer);
	const auto reference = std::exchange(lua_instancer.ref_InstanceElement, LUA_NOREF);
	if (reference != LUA_NOREF && reference != LUA_REFNIL)
		luaL_unref(state, LUA_REGISTRYINDEX, reference);
}]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/ElementInstancer.cpp" "${binding}"
        "e701769f63e9e2c092e89f0205b843b7322d3f8934d10e569d9950fb00c9e705")

    sharp_read_pinned_rmlui_source("${ownership}/LuaElementInstancer.cpp"
        "9f559c47b4147b2194b9e1bfdfcbfa72a8fec3e627a28a9db3c95745596766ec" binding)
    string(REPLACE [=[#include "LuaElementInstancer.h"]=] [=[#include "LuaElementInstancer.h"
#include "lua_registered_tags.hpp"]=] binding "${binding}")
    string(REPLACE [=[	PushFunctionsTable(L); // top of the table is now ELEMENTINSTANCERFUNCTIONS table
	lua_pushvalue(L, 1);   // copy of the function
	ref_InstanceElement = luaL_ref(L, -2);
	lua_pop(L, 1);         // pop the ELEMENTINSTANCERFUNCTIONS table]=] [=[	// The Lua userdata owns the callback reference and sets it after it owns this instancer.]=] binding "${binding}")
    string(REPLACE [=[	lua_State* L = Interpreter::GetLuaState();
	int top = lua_gettop(L);
	ElementPtr ret = nullptr;
	if (ref_InstanceElement != LUA_REFNIL && ref_InstanceElement != LUA_NOREF)
	{
		PushFunctionsTable(L);
		lua_rawgeti(L, -1, ref_InstanceElement); // push the function
		lua_pushstring(L, tag.c_str());          // push the tag
		if (Interpreter::ExecuteCall(1, 1))
		{
			if (auto* owner = sharp_lua::test_element_ptr(L, -1); owner && *owner)
				ret = std::move(*owner);
			else
				Log::Message(Log::LT_WARNING, "Lua element instancer did not return an available ElementPtr.");
		}]=] [=[	lua_State* L = Interpreter::GetLuaState();
	if (!L || !lua_checkstack(L, 2) || !sharp_lua::active_data_model_interpreter(L))
		return nullptr;

	const int top = lua_gettop(L);
	ElementPtr ret = nullptr;
	if (ref_InstanceElement != LUA_REFNIL && ref_InstanceElement != LUA_NOREF)
	{
		struct Request {
			LuaElementInstancer* instancer;
			const char* tag;
			ElementPtr* result;
		} request{this, tag.c_str(), &ret};
		// Lua 5.1 can run a throwing finalizer while pushing the tag or the error handler.
		// Keep all non-trivial C++ objects outside the protected trampoline.
		const lua_CFunction invoke = [](lua_State* state) -> int {
			auto& call = *static_cast<Request*>(lua_touserdata(state, 1));
			lua_settop(state, 0);
			lua_rawgeti(state, LUA_REGISTRYINDEX, call.instancer->ref_InstanceElement);
			lua_pushstring(state, call.tag);
			if (Interpreter::ExecuteCall(1, 1))
			{
				if (auto* owner = sharp_lua::test_element_ptr(state, -1); owner && *owner)
					*call.result = std::move(*owner);
				else
					Log::Message(Log::LT_WARNING, "Lua element instancer did not return an available ElementPtr.");
			}
			return 0;
		};

		sharp_lua::LuaTagInstantiationScope scope;
#if LUA_VERSION_NUM == 501
		const int status = lua_cpcall(L, invoke, &request);
#else
		lua_pushcfunction(L, invoke);
		lua_pushlightuserdata(L, &request);
		const int status = lua_pcall(L, 1, 0, 0);
#endif
		if (status != 0)
		{
			ret.reset();
			const char* error = lua_type(L, -1) == LUA_TSTRING ? lua_tostring(L, -1) : "Lua element instancing failed.";
			Log::Message(Log::LT_WARNING, "%s", error);
		}]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/LuaElementInstancer.cpp" "${binding}"
        "59b89c0be07a4201acf877c5b8a62afd2c64fd42b603fa235cb478c33f681c2b")
endfunction()
