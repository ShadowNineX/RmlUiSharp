# Keep the pinned registration tables and public proxy names. The getters publish
# an inline owner ticket instead of allocating a proxy containing a raw pointer.
function(sharp_guard_rmlui_lua_element_proxies source output)
    sharp_read_pinned_rmlui_source("${source}/ElementAttributesProxy.cpp"
        "a12b78ae0bcecce428ea0708d7a1c01615e24fb53f612c0f02142c39d0946845" binding)
    string(REPLACE [=[void ExtraInit<ElementAttributesProxy>(lua_State* L, int metatable_index)
{]=] [=[void ExtraInit<ElementAttributesProxy>(lua_State* L, int metatable_index)
{
	sharp_lua::init_element_proxy<ElementAttributesProxy>(L, metatable_index);]=] binding "${binding}")
    string(REPLACE [=[#include "Pairs.h"]=] [=[#include "lua_element_proxy.hpp"]=] binding "${binding}")
    string(REPLACE [=[		ElementAttributesProxy* obj = LuaType<ElementAttributesProxy>::check(L, 1);
		RMLUI_CHECK_OBJ(obj);
		const char* key = lua_tostring(L, 2);
		Variant* attr = obj->owner->GetAttribute(key);
		PushVariant(L, attr); // Utilities.h]=] [=[		auto* value = sharp_lua::ProxyStorage<sharp_lua::ProxyValue>::create(L);
		auto* owner = sharp_lua::proxy_owner<ElementAttributesProxy>(L);
		auto* attr = owner->GetAttribute(lua_tostring(L, 2));
		RMLUI_CHECK_OBJ(attr);
		value->copy_attribute(*attr);
		PushVariant(L, &value->attribute);]=] binding "${binding}")
    string(REPLACE [=[	ElementAttributesProxy* obj = LuaType<ElementAttributesProxy>::check(L, 1);
	RMLUI_CHECK_OBJ(obj);
	return MakePairs(L, obj->owner->GetAttributes());]=] [=[	return sharp_lua::proxy_pairs<ElementAttributesProxy>(L, [](lua_State* state) {
		return sharp_lua::next_proxy_pair<ElementAttributesProxy>(state,
			[](Element& owner, const String& key, sharp_lua::ProxyValue& value) {
				const auto* attribute = owner.GetAttribute(key);
				if (!attribute)
					return false;
				value.copy_attribute(*attribute);
				return true;
			},
			[](lua_State* vm, const sharp_lua::ProxyValue& value) { PushVariant(vm, &value.attribute); });
	}, [](Element& owner, auto& keys) {
		for (const auto& entry : owner.GetAttributes())
			keys.push_back(entry.first);
	});]=] binding "${binding}")
    foreach(method index pairs)
        string(REPLACE "lua_pushcfunction(L, ElementAttributesProxy__${method});"
            "lua_pushcfunction(L, ElementAttributesProxy__${method});\n\tsharp_lua::protect_element_closure(L);" binding "${binding}")
    endforeach()
    sharp_write_guarded_rmlui_source("${output}/ElementAttributesProxy.cpp" "${binding}"
        "8e16549c4635807e69a048580a5d343f923347711ea66f01b7c5000ede723532")

    sharp_read_pinned_rmlui_source("${source}/ElementChildNodesProxy.cpp"
        "e6fc69be3a362d2383f241cbaa56ee59707c58dcaa25b6b5682bd36c7d9d449b" binding)
    string(REPLACE [=[void ExtraInit<ElementChildNodesProxy>(lua_State* L, int metatable_index)
{]=] [=[void ExtraInit<ElementChildNodesProxy>(lua_State* L, int metatable_index)
{
	sharp_lua::init_element_proxy<ElementChildNodesProxy>(L, metatable_index);]=] binding "${binding}")
    string(REPLACE [=[#include "Pairs.h"]=] [=[#include "Pairs.h"
#include "lua_element_proxy.hpp"]=] binding "${binding}")
    string(REPLACE [=[		ElementChildNodesProxy* obj = LuaType<ElementChildNodesProxy>::check(L, 1);
		RMLUI_CHECK_OBJ(obj);
		int key = (int)luaL_checkinteger(L, 2);
		Element* child = obj->owner->GetChild(key - 1);]=] [=[		const int index = sharp_lua::proxy_index(L);
		auto* owner = sharp_lua::proxy_owner<ElementChildNodesProxy>(L);
		Element* child = owner->GetChild(index);]=] binding "${binding}")
    string(REPLACE [=[	return MakeIntPairs(L);]=] [=[	sharp_lua::proxy_owner<ElementChildNodesProxy>(L);
	return MakeIntPairs(L);]=] binding "${binding}")
    string(REPLACE [=[	ElementChildNodesProxy* obj = LuaType<ElementChildNodesProxy>::check(L, 1);
	RMLUI_CHECK_OBJ(obj);
	lua_pushinteger(L, obj->owner->GetNumChildren());
	;]=] [=[	auto* owner = sharp_lua::proxy_owner<ElementChildNodesProxy>(L);
	lua_pushinteger(L, owner->GetNumChildren());]=] binding "${binding}")
    foreach(method index pairs len)
        string(REPLACE "lua_pushcfunction(L, ElementChildNodesProxy__${method});"
            "lua_pushcfunction(L, ElementChildNodesProxy__${method});\n\tsharp_lua::protect_element_closure(L);" binding "${binding}")
    endforeach()
    sharp_write_guarded_rmlui_source("${output}/ElementChildNodesProxy.cpp" "${binding}"
        "69db9c5fcc7395faa06d953f2a3e214c05a0c796412a8fbc348e411a2bedbe98")

    sharp_read_pinned_rmlui_source("${source}/Elements/SelectOptionsProxy.cpp"
        "6454d8e415e464d124340a32142176588f186df4868b9a65d22798445d310038" binding)
    string(REPLACE [=[void ExtraInit<SelectOptionsProxy>(lua_State* L, int metatable_index)
{]=] [=[void ExtraInit<SelectOptionsProxy>(lua_State* L, int metatable_index)
{
	sharp_lua::init_element_proxy<SelectOptionsProxy>(L, metatable_index);]=] binding "${binding}")
    string(REPLACE [=[#include "SelectOptionsProxy.h"
#include "../Pairs.h"]=] [=[#include "Elements/SelectOptionsProxy.h"
#include "Element.h"
#include "Pairs.h"
#include "lua_element_proxy.hpp"]=] binding "${binding}")
    string(REPLACE [=[		SelectOptionsProxy* proxy = LuaType<SelectOptionsProxy>::check(L, 1);
		RMLUI_CHECK_OBJ(proxy);
		int index = (int)luaL_checkinteger(L, 2);
		Element* opt = proxy->owner->GetOption(index - 1);
		RMLUI_CHECK_OBJ(opt);
		lua_newtable(L);
		LuaType<Element>::push(L, opt, false);
		lua_setfield(L, -2, "element");
		lua_pushstring(L, opt->GetAttribute("value", String()).c_str());]=] [=[		const int index = sharp_lua::proxy_index(L);
		auto* value = sharp_lua::ProxyStorage<sharp_lua::ProxyValue>::create(L);
		auto* owner = sharp_lua::proxy_owner<SelectOptionsProxy>(L);
		auto* select = rmlui_dynamic_cast<ElementFormControlSelect*>(owner);
		RMLUI_CHECK_OBJ(select);
		Element* opt = select->GetOption(index);
		RMLUI_CHECK_OBJ(opt);
		const auto ticket = sharp_lua::capture_element(opt);
		value->text = opt->GetAttribute("value", String());
		lua_newtable(L);
		sharp_lua::push_element_ticket<Element>(L, ticket);
		lua_setfield(L, -2, "element");
		lua_pushstring(L, value->text.c_str());]=] binding "${binding}")
    string(REPLACE [=[	return MakeIntPairs(L);]=] [=[	sharp_lua::proxy_owner<SelectOptionsProxy>(L);
	return MakeIntPairs(L);]=] binding "${binding}")
    foreach(method index pairs)
        string(REPLACE "lua_pushcfunction(L, SelectOptionsProxy__${method});"
            "lua_pushcfunction(L, SelectOptionsProxy__${method});\n\tsharp_lua::protect_element_closure(L);" binding "${binding}")
    endforeach()
    sharp_write_guarded_rmlui_source("${output}/Elements/SelectOptionsProxy.cpp" "${binding}"
        "2269af852d2b14f99f75a29144fb624da5dbb9262230b6e09755d342abe69ae6")

    sharp_read_pinned_rmlui_source("${source}/ElementStyleProxy.cpp"
        "b01bda37a8dc93279a660a0a16126566c654dddf4f6bb93ac7e51753b0570dc4" binding)
    string(REPLACE [=[void ExtraInit<ElementStyleProxy>(lua_State* L, int metatable_index)
{]=] [=[void ExtraInit<ElementStyleProxy>(lua_State* L, int metatable_index)
{
	sharp_lua::init_element_proxy<ElementStyleProxy>(L, metatable_index);]=] binding "${binding}")
    string(REPLACE [=[#include "ElementStyleProxy.h"]=] [=[#include "ElementStyleProxy.h"
#include "lua_element_proxy.hpp"]=] binding "${binding}")
    string(REPLACE [=[		ElementStyleProxy* es = LuaType<ElementStyleProxy>::check(L, 1);
		RMLUI_CHECK_OBJ(es);
		const Property* prop = es->owner->GetProperty(lua_tostring(L, 2));
		RMLUI_CHECK_OBJ(prop)
		lua_pushstring(L, prop->ToString().c_str());]=] [=[		auto* value = sharp_lua::ProxyStorage<sharp_lua::ProxyValue>::create(L);
		auto* owner = sharp_lua::proxy_owner<ElementStyleProxy>(L);
		const Property* prop = owner->GetProperty(lua_tostring(L, 2));
		RMLUI_CHECK_OBJ(prop);
		value->text = prop->ToString();
		lua_pushstring(L, value->text.c_str());]=] binding "${binding}")
    string(REPLACE [=[	ElementStyleProxy* es = LuaType<ElementStyleProxy>::check(L, 1);
	RMLUI_CHECK_OBJ(es);]=] [=[	auto* owner = sharp_lua::proxy_owner<ElementStyleProxy>(L);]=] binding "${binding}")
    string(REPLACE [=[es->owner->]=] [=[owner->]=] binding "${binding}")
    string(REPLACE [=[struct ElementStyleProxyPairs {
	static int next(lua_State* L)
	{
		ElementStyleProxyPairs* self = static_cast<ElementStyleProxyPairs*>(lua_touserdata(L, lua_upvalueindex(1)));
		if (self->m_view.AtEnd())
		{
			return 0;
		}
		const auto& [key, property] = *self->m_view;
		String value;
		if (property.definition)
			property.definition->GetValue(value, property);
		else
			value = property.ToString();
		lua_pushlstring(L, key.c_str(), key.size());
		lua_pushlstring(L, value.c_str(), value.size());
		++self->m_view;
		return 2;
	}
	static int destroy(lua_State* L)
	{
		static_cast<ElementStyleProxyPairs*>(lua_touserdata(L, 1))->~ElementStyleProxyPairs();
		return 0;
	}
	static int constructor(lua_State* L, ElementStyleProxy* obj)
	{
		void* storage = lua_newuserdata(L, sizeof(ElementStyleProxyPairs));
		if (luaL_newmetatable(L, "RmlUi::Lua::ElementStyleProxyPairs"))
		{
			static luaL_Reg mt[] = {
				{"__gc", destroy},
				{NULL, NULL},
			};
			luaL_setfuncs(L, mt, 0);
		}
		lua_setmetatable(L, -2);
		lua_pushcclosure(L, next, 1);
		new (storage) ElementStyleProxyPairs(obj);
		return 1;
	}
	ElementStyleProxyPairs(ElementStyleProxy* obj) : m_view(obj->owner->IterateLocalProperties(nullptr)) {}
	PropertiesIteratorView m_view;
};

int ElementStyleProxy__pairs(lua_State* L)
{
	ElementStyleProxy* obj = LuaType<ElementStyleProxy>::check(L, 1);
	RMLUI_CHECK_OBJ(obj);
	ElementStyleProxyPairs::constructor(L, obj);
	return 1;
}]=] [=[static bool ReadLocalStyle(Element& owner, const String& key, sharp_lua::ProxyValue& value)
{
	const Property* property = owner.GetLocalProperty(key);
	if (!property)
	{
		// Unresolved var() shorthands appear in IterateLocalProperties but not GetLocalProperty.
		for (auto view = owner.IterateLocalProperties(nullptr); !view.AtEnd(); ++view)
		{
			const auto& [name, candidate] = *view;
			if (name == key)
			{
				property = &candidate;
				break;
			}
		}
	}
	if (!property)
		return false;
	if (property->definition)
		property->definition->GetValue(value.text, *property);
	else
		value.text = property->ToString();
	return true;
}

int ElementStyleProxy__pairs(lua_State* L)
{
	return sharp_lua::proxy_pairs<ElementStyleProxy>(L, [](lua_State* state) {
		return sharp_lua::next_proxy_pair<ElementStyleProxy>(state, ReadLocalStyle,
			[](lua_State* vm, const sharp_lua::ProxyValue& value) {
				lua_pushlstring(vm, value.text.c_str(), value.text.size());
			});
	}, [](Element& owner, auto& keys) {
		for (auto view = owner.IterateLocalProperties(nullptr); !view.AtEnd(); ++view)
			keys.push_back((*view).first);
	});
}]=] binding "${binding}")
    foreach(method index newindex pairs)
        string(REPLACE "lua_pushcfunction(L, ElementStyleProxy__${method});"
            "lua_pushcfunction(L, ElementStyleProxy__${method});\n\tsharp_lua::protect_element_closure(L);" binding "${binding}")
    endforeach()
    sharp_write_guarded_rmlui_source("${output}/ElementStyleProxy.cpp" "${binding}"
        "e8063f277c38d0bc93f2f279a85436d9754ba40dcf8e3efe5bdde5b802760dfd")
endfunction()
