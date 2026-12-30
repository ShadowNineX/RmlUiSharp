# Generate a private include tree for every embedded VM. Quoted includes in
# the upstream umbrella and utility headers must also resolve through it.
function(sharp_guard_rmlui_lua_element_types source output)
    file(MAKE_DIRECTORY "${output}/Lua")
    foreach(header Lua.h Lua/LuaType.h Lua/LuaType.inl Lua/Utilities.h)
        set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${source}/${header}")
    endforeach()

    sharp_read_pinned_rmlui_source("${source}/Lua.h"
        "0890bbf4b8cee5746497519daf4827d8e2c51083337497ecf7a27acc863861c1" binding)
    string(REPLACE [=[#include "Lua/Lua.h"]=] [=[#include <RmlUi/Lua/Lua.h>]=] binding "${binding}")
    string(REPLACE [=[#include "Lua/IncludeLua.h"]=] [=[#include <RmlUi/Lua/IncludeLua.h>]=] binding "${binding}")
    string(REPLACE [=[#include "Lua/Interpreter.h"]=] [=[#include <RmlUi/Lua/Interpreter.h>]=] binding "${binding}")
    string(REPLACE [=[#include "Lua/LuaType.h"]=] [=[#include <RmlUi/Lua/LuaType.h>]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Lua.h" "${binding}"
        "c5a18494da548212fd60fc710b148b1a12c516beb4e96183766685004e4c3fb8")

    sharp_read_pinned_rmlui_source("${source}/Lua/LuaType.h"
        "5472d86074ea3427a7f1e5191e8b9d0700ebe4b571e387f9e3699e394ea470d9" binding)
    string(REPLACE [=[#include "Header.h"]=] [=[#include <RmlUi/Lua/Header.h>]=] binding "${binding}")
    string(REPLACE [=[#include "IncludeLua.h"]=] [=[#include <RmlUi/Lua/IncludeLua.h>]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Lua/LuaType.h" "${binding}"
        "cb9ab4253aad2a9ca54970a58ac8d9894ce9ed027b17be5311e0aad448ac232b")

    sharp_read_pinned_rmlui_source("${source}/Lua/LuaType.inl"
        "5bee7a66006a4f2ccbf040622e2bebbc58ae074b5a46b0de17e98e4c8fe9ac04" binding)
    string(REPLACE [=[namespace Rml {
namespace Lua {]=] [=[#include "lua_element_borrow.hpp"
#include "lua_owned_values.hpp"

namespace Rml {
namespace Lua {]=] binding "${binding}")
    string(REPLACE [=[	int LuaType<T>::push(lua_State* L, T* obj, bool gc)
	{]=] [=[	int LuaType<T>::push(lua_State* L, T* obj, bool gc)
	{
		if constexpr (sharp_lua::owned_value_type<T>)
		{
			if (gc && obj)
			{
				// Consume the transferred allocation before any Lua call can longjmp.
				const T copy = *obj;
				delete obj;
				if (!sharp_lua::push_owned_value(L, copy))
					return luaL_error(L, "Could not create an owned RmlUi value");
				return lua_gettop(L);
			}
		}
		if constexpr (sharp_lua::element_view<T>)
		{
			if (gc) return luaL_error(L, "Element owners require a reserved Lua slot");
			return sharp_lua::push_element_ticket<T>(L, sharp_lua::capture_element(obj));
		}]=] binding "${binding}")
    string(REPLACE [=[	T* LuaType<T>::check(lua_State* L, int narg)
	{]=] [=[	T* LuaType<T>::check(lua_State* L, int narg)
	{
		if constexpr (sharp_lua::owned_value_type<T>)
		{
			if (auto* slot = sharp_lua::test_owned_value<T>(L, narg))
				return &slot->value;
			// Vector2i constructors and context getters always return owned copies.
			if constexpr (std::is_same_v<T, Rml::Vector2i>)
				return nullptr;
		}
		if constexpr (sharp_lua::element_view<T>)
			return sharp_lua::check_element<T>(L, narg);]=] binding "${binding}")
    string(REPLACE [=[	int LuaType<T>::thunk(lua_State* L)
	{]=] [=[	int LuaType<T>::thunk(lua_State* L)
	{
		if constexpr (sharp_lua::element_view<T>)
			return sharp_lua::element_thunk<T>(L);]=] binding "${binding}")
    string(REPLACE [=[	int LuaType<T>::gc_T(lua_State* L)
	{]=] [=[	int LuaType<T>::gc_T(lua_State* L)
	{
		if constexpr (sharp_lua::owned_value_type<T>)
		{
			if (auto* slot = sharp_lua::test_owned_value<T>(L, 1))
			{
				slot->header.cookie = nullptr;
				return 0;
			}
		}
		if constexpr (sharp_lua::element_view<T>)
			return sharp_lua::collect_element(L);]=] binding "${binding}")
    string(REPLACE [=[	int LuaType<T>::tostring_T(lua_State* L)
	{]=] [=[	int LuaType<T>::tostring_T(lua_State* L)
	{
		if constexpr (sharp_lua::owned_value_type<T>)
		{
			if (auto* slot = sharp_lua::test_owned_value<T>(L, 1))
			{
				char buff[max_pointer_string_size];
				tostring(buff, sizeof(buff), &slot->value);
				lua_pushfstring(L, "%s (%s)", GetTClassName<T>(), buff);
				return 1;
			}
		}
		if constexpr (sharp_lua::element_view<T>)
			return sharp_lua::element_tostring<T>(L);]=] binding "${binding}")
    string(REPLACE [=[	int LuaType<T>::eq_T(lua_State* L)
	{]=] [=[	int LuaType<T>::eq_T(lua_State* L)
	{
		if constexpr (sharp_lua::element_view<T>)
			return sharp_lua::equal_elements(L);]=] binding "${binding}")
    string(REPLACE [=[	int LuaType<T>::index(lua_State* L)
	{]=] [=[	int LuaType<T>::index(lua_State* L)
	{
		if constexpr (sharp_lua::element_view<T>)
			sharp_lua::check_element_ticket(L, 1);]=] binding "${binding}")
    string(REPLACE [=[	int LuaType<T>::newindex(lua_State* L)
	{]=] [=[	int LuaType<T>::newindex(lua_State* L)
	{
		if constexpr (sharp_lua::element_view<T>)
			sharp_lua::check_element_ticket(L, 1);]=] binding "${binding}")
    # Wrap the registered functions themselves, including inherited entries and direct table calls.
    string(REPLACE [=[			lua_pushcfunction(L, m->func);]=] [=[			lua_pushcfunction(L, m->func);
			if constexpr (sharp_lua::element_view<T>)
				sharp_lua::protect_element_closure(L);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Lua/LuaType.inl" "${binding}"
        "85728de6c8cc6cabcfb3f5c623982a2838003e0f7b82a3ba8667f466faadca55")

    sharp_read_pinned_rmlui_source("${source}/Lua/Utilities.h"
        "846e69a3b6485940b116d231c32c3a13e5920c2173a056f87d87210fd48b5e97" binding)
    string(REPLACE [=[#include "Header.h"]=] [=[#include <RmlUi/Lua/Header.h>]=] binding "${binding}")
    string(REPLACE [=[#include "IncludeLua.h"]=] [=[#include <RmlUi/Lua/IncludeLua.h>]=] binding "${binding}")
    string(REPLACE [=[#include "LuaType.h"]=] [=[#include <RmlUi/Lua/LuaType.h>]=] binding "${binding}")
    string(REPLACE [=[		Element* ele = LuaType<Element>::check(L, 1);
		RMLUI_CHECK_OBJ(ele);
		LuaType<ToType>::push(L, (ToType*)ele, false);
		return 1;]=] [=[		return sharp_lua::cast_element<ToType>(L);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Lua/Utilities.h" "${binding}"
        "7c888ff4d3874f9b05e9a39f4ba708dff9ac8fa6a702de272949d456497e8475")
endfunction()
