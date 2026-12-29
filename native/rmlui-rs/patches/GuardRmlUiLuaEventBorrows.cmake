# Guard Event borrows without changing the layout of upstream Event or Element.
function(sharp_guard_rmlui_core_event_borrows source output)
    sharp_read_pinned_rmlui_source("${source}/Event.cpp"
        "ffa07714b619cd3f41c45ecb74fdb8ae2e5c45953b4eaceb9f3f663a40d40fa9" binding)
    string(REPLACE [=[#include "../../Include/RmlUi/Core/EventInstancer.h"]=] [=[#include "../../Include/RmlUi/Core/EventInstancer.h"
#define SHARP_LUA_EVENT_BORROW_IMPLEMENTATION
#include "lua_event_borrow_core.hpp"]=] binding "${binding}")
    string(REPLACE [=[Event::~Event() {}]=] [=[Event::~Event()
{
	sharp::forget_lua_event(*this);
}]=] binding "${binding}")
    string(REPLACE [=[	current_element = element;
	if (has_mouse_position)]=] [=[	current_element = element;
	sharp::update_lua_event_current(*this, element);
	if (has_mouse_position)]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Event.cpp" "${binding}"
        "f14f332018274b9abc746694c577806469fb2099cfda13ca4dadc1275cb237da")
endfunction()

function(sharp_guard_rmlui_lua_event_borrows source output)
    sharp_read_pinned_rmlui_source("${source}/Event.cpp"
        "4555b1cb932184a45c7ebe7dbf18f54526a3b693088ff5c40ffeb32c49af7216" binding)
    string(REPLACE [=[#include "EventParametersProxy.h"]=] [=[#include "EventParametersProxy.h"
#include "lua_event_borrow.hpp"]=] binding "${binding}")
    string(REPLACE [=[void ExtraInit<Event>(lua_State* /*L*/, int /*metatable_index*/)
{
	return;
}]=] [=[void ExtraInit<Event>(lua_State* L, int metatable_index)
{
	// Event userdata never own the native event.
	lua_pushcfunction(L, [](lua_State*) { return 0; });
	lua_setfield(L, metatable_index, "__gc");
	lua_pushcfunction(L, sharp_lua::event_tostring);
	lua_setfield(L, metatable_index, "__tostring");
	lua_pushcfunction(L, sharp_lua::equal_event_identities);
	lua_setfield(L, metatable_index, "__eq");
}]=] binding "${binding}")
    string(REPLACE [=[Element* ele = evt->GetCurrentElement();]=] [=[Element* ele = sharp::lua_event_endpoint(*evt, true);]=] binding "${binding}")
    string(REPLACE [=[Element* target = evt->GetTargetElement();]=] [=[Element* target = sharp::lua_event_endpoint(*evt, false);]=] binding "${binding}")
    string(REPLACE [=[	Event* evt = LuaType<Event>::check(L, 1);
	RMLUI_CHECK_OBJ(evt);
	EventParametersProxy* proxy = new EventParametersProxy();
	proxy->owner = evt;
	LuaType<EventParametersProxy>::push(L, proxy, true);]=] [=[	LuaType<Event>::check(L, 1);
	auto* proxy = new EventParametersProxy{};
	const int index = LuaType<EventParametersProxy>::push(L, proxy, true);
	sharp_lua::set_event_parameters_owner(L, index, 1);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Event.cpp" "${binding}"
        "bde46886ddd524a0bb1c4a746671ee7d8efc3bc3ed7d309911f463fba7c3a29c")

    sharp_read_pinned_rmlui_source("${source}/EventParametersProxy.cpp"
        "e1991d3ba12b3e58330b45c252e82164687fa06ce6527e25448855e5aee52466" binding)
    string(REPLACE [=[#include "Pairs.h"]=] [=[#include "lua_event_borrow.hpp"]=] binding "${binding}")
    string(REPLACE [=[		EventParametersProxy* obj = LuaType<EventParametersProxy>::check(L, 1);
		RMLUI_CHECK_OBJ(obj);
		const char* key = lua_tostring(L, 2);
		auto it = obj->owner->GetParameters().find(key);
		const Variant* param = (it == obj->owner->GetParameters().end() ? nullptr : &it->second);
		if (obj->owner->GetId() == EventId::Tabchange]=] [=[		sharp_lua::push_event_parameters_owner(L, 1);
		auto* event = sharp_lua::check_event(L, -1);
		lua_pop(L, 1);
		const char* key = lua_tostring(L, 2);
		const auto& parameters = event->GetParameters();
		auto it = parameters.find(key);
		const Variant* param = (it == parameters.end() ? nullptr : &it->second);
		if (event->GetId() == EventId::Tabchange]=] binding "${binding}")
    string(REPLACE [=[int EventParametersProxy__pairs(lua_State* L)
{
	EventParametersProxy* obj = LuaType<EventParametersProxy>::check(L, 1);
	RMLUI_CHECK_OBJ(obj);
	return MakePairs(L, obj->owner->GetParameters());
}]=] [=[static int EventParametersNext(lua_State* L)
{
	const auto* event = sharp_lua::check_event(L, lua_upvalueindex(1));
	const auto& parameters = event->GetParameters();
	int index = static_cast<int>(lua_tointeger(L, lua_upvalueindex(3)));
	while (true)
	{
		lua_rawgeti(L, lua_upvalueindex(2), ++index);
		if (lua_isnil(L, -1))
			return 0;

		lua_pushinteger(L, index);
		lua_replace(L, lua_upvalueindex(3));
		const auto found = parameters.find(lua_tostring(L, -1));
		if (found != parameters.end())
		{
			PushVariant(L, &found->second);
			return 2;
		}
		lua_pop(L, 1);
	}
}

int EventParametersProxy__pairs(lua_State* L)
{
	sharp_lua::push_event_parameters_owner(L, 1);
	const auto* event = sharp_lua::check_event(L, -1);

	// Keep the event identity and copy the keys, never native dictionary iterators.
	lua_newtable(L);
	int index = 0;
	for (const auto& entry : event->GetParameters())
	{
		lua_pushlstring(L, entry.first.data(), entry.first.size());
		lua_rawseti(L, -2, ++index);
	}
	lua_pushinteger(L, 0);
	lua_pushcclosure(L, EventParametersNext, 3);
	return 1;
}]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/EventParametersProxy.cpp" "${binding}"
        "8b5171b3f9cdd3a21e0c469249e75527902d6d49f7bef6b835657e10173b912a")
endfunction()
