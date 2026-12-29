# Compose lifetime-safe producers with the existing context and event source guards.
function(sharp_guard_rmlui_lua_element_ownership source baseline output)
    sharp_read_pinned_rmlui_source("${source}/Element.cpp"
        "de42fbf586ba02d12547610f6de69e845809c05f493df18d07e9a05a3067e7a9" binding)
    string(REPLACE [=[#include "Element.h"]=] [=[#include "Element.h"
#include "lua_element_ownership.hpp"
#include "lua_element_proxy.hpp"]=] binding "${binding}")
    string(REPLACE [=[	const char* tag = luaL_checkstring(L, 1);
	Element* ele = new Element(tag);
	LuaType<Element>::push(L, ele, true);
	return 1;]=] [=[	return sharp_lua::create_direct_element(L);]=] binding "${binding}")
    string(REPLACE [=[	if (listener != nullptr)
	{
		obj->AddEventListener(event, listener, capture);
	}]=] [=[	if (listener != nullptr)
	{
		if (auto* live = sharp::resolve_lua_element(receiver.element, receiver.generation))
			live->AddEventListener(event, listener, capture);
		else
		{
			delete listener;
			return luaL_error(L, "RmlUi element has ended");
		}
	}]=] binding "${binding}")
    string(REPLACE [=[int ElementAddEventListener(lua_State* L, Element* obj)
{]=] [=[int ElementAddEventListener(lua_State* L, Element* obj)
{
	const auto receiver = sharp_lua::check_element_ticket(L, lua_upvalueindex(2));]=] binding "${binding}")
    string(REPLACE [=[	LuaEventListener* listener = nullptr;
	int type = lua_type(L, 2);]=] [=[	obj = sharp_lua::require_element(L, receiver);
	LuaEventListener* listener = nullptr;
	int type = lua_type(L, 2);]=] binding "${binding}")
    string(REPLACE [=[	ElementPtr* element = LuaType<ElementPtr>::check(L, 1);
	if (*element)
	{
		Element* child = obj->AppendChild(std::move(*element));
		LuaType<Element>::push(L, child, false);
	}]=] [=[	auto* element = sharp_lua::require_element_ptr(L, 1);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	if (*element)
	{
		const auto child = sharp_lua::capture_element(element->get());
		const auto* inserted = obj->AppendChild(std::move(*element));
		sharp_lua::push_element_ticket<Element>(L, inserted == child.element ? child : sharp_lua::ElementTicket{});
	}]=] binding "${binding}")
    string(REPLACE [=[	ElementPtr* element = LuaType<ElementPtr>::check(L, 1);
	Element* adjacent = LuaType<Element>::check(L, 2);
	if (*element)
	{
		Element* inserted = obj->InsertBefore(std::move(*element), adjacent);
		LuaType<Element>::push(L, inserted, false);
	}]=] [=[	auto* adjacent = lua_isnoneornil(L, 2) ? nullptr : sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, 2));
	auto* element = sharp_lua::require_element_ptr(L, 1);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	if (*element)
	{
		const auto child = sharp_lua::capture_element(element->get());
		const auto* inserted = obj->InsertBefore(std::move(*element), adjacent);
		sharp_lua::push_element_ticket<Element>(L, inserted == child.element ? child : sharp_lua::ElementTicket{});
	}]=] binding "${binding}")
    string(REPLACE [=[	Element* element = LuaType<Element>::check(L, 1);
	lua_pushboolean(L, static_cast<bool>(obj->RemoveChild(element)));]=] [=[	auto* element = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, 1));
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	lua_pushboolean(L, static_cast<bool>(obj->RemoveChild(element)));]=] binding "${binding}")
    string(REPLACE [=[	ElementPtr* inserted = LuaType<ElementPtr>::check(L, 1);
	Element* replaced = LuaType<Element>::check(L, 2);
	if (*inserted)
		lua_pushboolean(L, static_cast<bool>(obj->ReplaceChild(std::move(*inserted), replaced)));
	else
		Log::Message(Log::LT_WARNING, "Could not replace child in element '%s', as the child was null. Was it already moved from?",
			obj->GetAddress().c_str());]=] [=[	auto* replaced = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, 2));
	auto* inserted = sharp_lua::require_element_ptr(L, 1);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	if (*inserted)
		lua_pushboolean(L, static_cast<bool>(obj->ReplaceChild(std::move(*inserted), replaced)));
	else
	{
		Log::Message(Log::LT_WARNING, "Could not replace child in element '%s', as the child was null. Was it already moved from?",
			obj->GetAddress().c_str());
		lua_pushboolean(L, false);
	}]=] binding "${binding}")
    string(REPLACE [=[	ElementList list;
	obj->GetElementsByTagName(list, tag);
	lua_newtable(L);
	for (unsigned int i = 0; i < list.size(); i++)
	{
		PushIndex(L, i);
		LuaType<Element>::push(L, list[i], false);
		lua_settable(L, -3); //-3 is the table
	}
	return 1;]=] [=[	const auto receiver = sharp_lua::check_element_ticket(L, lua_upvalueindex(2));
	auto** results = sharp_lua::reserve_element_tickets(L);
	obj = sharp_lua::require_element(L, receiver);
	if (!sharp_lua::snapshot_element_results(**results, [obj, tag](ElementList& elements) {
		obj->GetElementsByTagName(elements, tag);
	}))
		return luaL_error(L, "Could not snapshot RmlUi element results");
	return sharp_lua::push_element_results(L, **results);]=] binding "${binding}")
    string(REPLACE [=[	ElementList list;
	obj->QuerySelectorAll(list, tag);
	lua_newtable(L);
	for (unsigned int i = 0; i < list.size(); i++)
	{
		PushIndex(L, i);
		LuaType<Element>::push(L, list[i], false);
		lua_settable(L, -3); //-3 is the table
	}
	return 1;]=] [=[	const auto receiver = sharp_lua::check_element_ticket(L, lua_upvalueindex(2));
	auto** results = sharp_lua::reserve_element_tickets(L);
	obj = sharp_lua::require_element(L, receiver);
	if (!sharp_lua::snapshot_element_results(**results, [obj, tag](ElementList& elements) {
		obj->QuerySelectorAll(elements, tag);
	}))
		return luaL_error(L, "Could not snapshot RmlUi element results");
	return sharp_lua::push_element_results(L, **results);]=] binding "${binding}")
    string(REPLACE [=[	const char* event = luaL_checkstring(L, 1);
	Dictionary params;
	lua_pushnil(L); // becauase lua_next pops a key from the stack first, we don't want to pop the table]=] [=[	const char* event = luaL_checkstring(L, 1);
	luaL_checktype(L, 2, LUA_TTABLE);
	lua_pushnil(L);
	while (lua_next(L, 2) != 0)
	{
		if (lua_type(L, -2) != LUA_TSTRING)
			return luaL_argerror(L, 2, "event parameter keys must be strings");
		lua_pop(L, 1);
	}

	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	Dictionary params;
	lua_pushnil(L);]=] binding "${binding}")
    string(REPLACE [=[const char* key = luaL_checkstring(L, -2); // key HAS to be a string, or things will go bad]=] [=[const char* key = lua_tostring(L, -2);]=] binding "${binding}")
    string(REPLACE [=[	const char* name = luaL_checkstring(L, 1);
	Variant* var = obj->GetAttribute]=] [=[	const char* name = luaL_checkstring(L, 1);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	Variant* var = obj->GetAttribute]=] binding "${binding}")
    string(REPLACE [=[	const char* id = luaL_checkstring(L, 1);
	Element* ele = obj->GetElementById]=] [=[	const char* id = luaL_checkstring(L, 1);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	Element* ele = obj->GetElementById]=] binding "${binding}")
    string(REPLACE [=[	const char* sel = luaL_checkstring(L, 1);
	Element* ele = obj->QuerySelector]=] [=[	const char* sel = luaL_checkstring(L, 1);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	Element* ele = obj->QuerySelector]=] binding "${binding}")
    string(REPLACE [=[	const char* tag = luaL_checkstring(L, 1);
	lua_pushboolean(L, obj->Matches]=] [=[	const char* tag = luaL_checkstring(L, 1);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	lua_pushboolean(L, obj->Matches]=] binding "${binding}")
    string(REPLACE [=[	const char* name = luaL_checkstring(L, 1);
	lua_pushboolean(L, obj->HasAttribute]=] [=[	const char* name = luaL_checkstring(L, 1);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	lua_pushboolean(L, obj->HasAttribute]=] binding "${binding}")
    string(REPLACE [=[	const char* name = luaL_checkstring(L, 1);
	lua_pushboolean(L, obj->IsClassSet]=] [=[	const char* name = luaL_checkstring(L, 1);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	lua_pushboolean(L, obj->IsClassSet]=] binding "${binding}")
    string(REPLACE [=[	const char* name = luaL_checkstring(L, 1);
	obj->RemoveAttribute]=] [=[	const char* name = luaL_checkstring(L, 1);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	obj->RemoveAttribute]=] binding "${binding}")
    string(REPLACE [=[	const char* value = luaL_checkstring(L, 2);
	obj->SetAttribute]=] [=[	const char* value = luaL_checkstring(L, 2);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	obj->SetAttribute]=] binding "${binding}")
    string(REPLACE [=[	bool value = RMLUI_CHECK_BOOL(L, 2);
	obj->SetClass]=] [=[	bool value = RMLUI_CHECK_BOOL(L, 2);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	obj->SetClass]=] binding "${binding}")
    string(REPLACE [=[	const char* name = luaL_checkstring(L, 2);
	ele->SetClassNames]=] [=[	const char* name = luaL_checkstring(L, 2);
	ele = LuaType<Element>::check(L, 1);
	RMLUI_CHECK_OBJ(ele);
	ele->SetClassNames]=] binding "${binding}")
    string(REPLACE [=[	const char* id = luaL_checkstring(L, 2);
	ele->SetId]=] [=[	const char* id = luaL_checkstring(L, 2);
	ele = LuaType<Element>::check(L, 1);
	RMLUI_CHECK_OBJ(ele);
	ele->SetId]=] binding "${binding}")
    string(REPLACE [=[	const char* rml = luaL_checkstring(L, 2);
	ele->SetInnerRML]=] [=[	const char* rml = luaL_checkstring(L, 2);
	ele = LuaType<Element>::check(L, 1);
	RMLUI_CHECK_OBJ(ele);
	ele->SetInnerRML]=] binding "${binding}")
    string(REPLACE [=[	float scroll = (float)luaL_checknumber(L, 2);
	ele->SetScrollLeft]=] [=[	float scroll = (float)luaL_checknumber(L, 2);
	ele = LuaType<Element>::check(L, 1);
	RMLUI_CHECK_OBJ(ele);
	ele->SetScrollLeft]=] binding "${binding}")
    string(REPLACE [=[	float scroll = (float)luaL_checknumber(L, 2);
	ele->SetScrollTop]=] [=[	float scroll = (float)luaL_checknumber(L, 2);
	ele = LuaType<Element>::check(L, 1);
	RMLUI_CHECK_OBJ(ele);
	ele->SetScrollTop]=] binding "${binding}")
    string(REPLACE [=[	ElementAttributesProxy* proxy = new ElementAttributesProxy();
	proxy->owner = ele;
	LuaType<ElementAttributesProxy>::push(L, proxy, true);]=] [=[	sharp_lua::push_element_proxy<ElementAttributesProxy>(L, ele);]=] binding "${binding}")
    string(REPLACE [=[	ElementChildNodesProxy* ecnp = new ElementChildNodesProxy();
	ecnp->owner = ele;
	LuaType<ElementChildNodesProxy>::push(L, ecnp, true);]=] [=[	sharp_lua::push_element_proxy<ElementChildNodesProxy>(L, ele);]=] binding "${binding}")
    string(REPLACE [=[	ElementStyleProxy* prox = new ElementStyleProxy();
	prox->owner = ele;
	LuaType<ElementStyleProxy>::push(L, prox, true);]=] [=[	sharp_lua::push_element_proxy<ElementStyleProxy>(L, ele);]=] binding "${binding}")
    string(REPLACE [=[LuaType<Element>::push(L, ele, false);]=] [=[sharp_lua::push_element_ticket<Element>(L, sharp_lua::capture_element(ele));]=] binding "${binding}")
    string(REPLACE [=[LuaType<Element>::push(L, child, false);]=] [=[sharp_lua::push_element_ticket<Element>(L, sharp_lua::capture_element(child));]=] binding "${binding}")
    string(REPLACE [=[LuaType<Element>::push(L, sibling, false);]=] [=[sharp_lua::push_element_ticket<Element>(L, sharp_lua::capture_element(sibling));]=] binding "${binding}")
    string(REPLACE [=[LuaType<Element>::push(L, parent, false);]=] [=[sharp_lua::push_element_ticket<Element>(L, sharp_lua::capture_element(parent));]=] binding "${binding}")
    string(REPLACE [=[LuaType<Document>::push(L, doc, false);]=] [=[sharp_lua::push_element_ticket<Document>(L, sharp_lua::capture_element(doc));]=] binding "${binding}")
    string(REPLACE [=[void ExtraInit<ElementPtr>(lua_State* /*L*/, int /*metatable_index*/)
{
	return;
}]=] [=[void ExtraInit<ElementPtr>(lua_State* L, int metatable_index)
{
	sharp_lua::register_element_ptr(L, metatable_index);
}]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Element.cpp" "${binding}"
        "3ea679a7d87233caea268f7fb8f112c3f3401ff4e49b35327f93c45a27f6386f")

    sharp_read_pinned_rmlui_source("${source}/Elements/ElementFormControlSelect.cpp"
        "99f4cee1fc36f65b2adec65f9d84db7a740c7cd332d2508448cfb1efd4e7e42a" binding)
    string(REPLACE [=[#include "ElementFormControlSelect.h"]=] [=[#include "ElementFormControlSelect.h"
#include "lua_element_proxy.hpp"]=] binding "${binding}")
    string(REPLACE [=[	SelectOptionsProxy* proxy = new SelectOptionsProxy();
	proxy->owner = obj;
	LuaType<SelectOptionsProxy>::push(L, proxy, true);]=] [=[	sharp_lua::push_element_proxy<SelectOptionsProxy>(L, obj);]=] binding "${binding}")
    string(REPLACE [=[	int selection = GetIndex(L, 2);
	obj->SetSelection(selection);]=] [=[	int selection = GetIndex(L, 2);
	obj = LuaType<ElementFormControlSelect>::check(L, 1);
	RMLUI_CHECK_OBJ(obj);
	obj->SetSelection(selection);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Elements/ElementFormControlSelect.cpp" "${binding}"
        "08474c81a43cdd111768465a23783ce7477fa3ba082be3abfd9e781762c62800")

    sharp_read_pinned_rmlui_source("${baseline}/Document.cpp"
        "43f5806fc250e219affc8c86c04226754bf63cf6d1cafbd8120f8b5d573ec369" binding)
    string(REPLACE [=[#include "Document.h"]=] [=[#include "Document.h"
#include "lua_element_ownership.hpp"]=] binding "${binding}")
    string(REPLACE [=[int DocumentCreateElement(lua_State* L, Document* obj)
{
	const char* tag = luaL_checkstring(L, 1);
	ElementPtr* ele = new ElementPtr(obj->CreateElement(tag));
	LuaType<ElementPtr>::push(L, ele, true);
	return 1;
}]=] [=[int DocumentCreateElement(lua_State* L, Document* /*obj*/)
{
	return sharp_lua::create_document_element(L, false);
}]=] binding "${binding}")
    string(REPLACE [=[int DocumentCreateTextNode(lua_State* L, Document* obj)
{
	// need ElementText object first
	const char* text = luaL_checkstring(L, 1);
	ElementPtr* et = new ElementPtr(obj->CreateTextNode(text));
	LuaType<ElementPtr>::push(L, et, true);
	return 1;
}]=] [=[int DocumentCreateTextNode(lua_State* L, Document* /*obj*/)
{
	return sharp_lua::create_document_element(L, true);
}]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Document.cpp" "${binding}"
        "5267efcb25cf3f32466bdca47186d4d4cff6da0aae0703e8389b813bd7e752d0")

    sharp_read_pinned_rmlui_source("${source}/LuaElementInstancer.cpp"
        "7af763eed9fe8995874a5c7a474f0bde5ddaf21b361801150eb9b6b79605683c" binding)
    string(REPLACE [=[#include "LuaElementInstancer.h"]=] [=[#include "LuaElementInstancer.h"
#include "lua_element_ownership.hpp"]=] binding "${binding}")
    string(REPLACE [=[		Interpreter::ExecuteCall(1, 1);          // we pass in a string, and we want to get an Element back
		ret = std::move(*LuaType<ElementPtr>::check(L, -1));]=] [=[		if (Interpreter::ExecuteCall(1, 1))
		{
			if (auto* owner = sharp_lua::test_element_ptr(L, -1); owner && *owner)
				ret = std::move(*owner);
			else
				Log::Message(Log::LT_WARNING, "Lua element instancer did not return an available ElementPtr.");
		}]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/LuaElementInstancer.cpp" "${binding}"
        "9f559c47b4147b2194b9e1bfdfcbfa72a8fec3e627a28a9db3c95745596766ec")

    sharp_read_pinned_rmlui_source("${baseline}/Context.cpp"
        "292fabe2502bb41397f9a00f4d61df02b63f1486d28f11b5af7f0ef1c95391d2" binding)
    string(REPLACE [=[#include "Context.h"]=] [=[#include "Context.h"
#include "lua_element_borrow.hpp"]=] binding "${binding}")
    string(REPLACE [=[LuaType<Document>::push(L, doc, false);]=] [=[sharp_lua::push_element_ticket<Document>(L, sharp_lua::capture_element(doc));]=] binding "${binding}")
    string(REPLACE [=[LuaType<Element>::push(L, cont->GetFocusElement());]=] [=[sharp_lua::push_element_ticket<Element>(L, sharp_lua::capture_element(cont->GetFocusElement()));]=] binding "${binding}")
    string(REPLACE [=[LuaType<Element>::push(L, cont->GetHoverElement());]=] [=[sharp_lua::push_element_ticket<Element>(L, sharp_lua::capture_element(cont->GetHoverElement()));]=] binding "${binding}")
    string(REPLACE [=[LuaType<Element>::push(L, cont->GetRootElement());]=] [=[sharp_lua::push_element_ticket<Element>(L, sharp_lua::capture_element(cont->GetRootElement()));]=] binding "${binding}")
    string(REPLACE [=[	Document* doc = LuaType<Document>::check(L, 1);
	obj->UnloadDocument(doc);]=] [=[	Document* doc = LuaType<Document>::check(L, 1);
	if (!doc) return luaL_argerror(L, 1, "expected an RmlUi Document");
	obj->UnloadDocument(doc);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Context.cpp" "${binding}"
        "5586675896ed55e415d870427faf7a4bbca0e1f59c610207d6346c04dc657055")

    sharp_read_pinned_rmlui_source("${baseline}/ContextDocumentsProxy.cpp"
        "ad876e8cdda60c10ff41733d7c48388ac9d3ddaeb833b433c1e3760d4c2f1892" binding)
    string(REPLACE [=[#include "ContextDocumentsProxy.h"]=] [=[#include "ContextDocumentsProxy.h"
#include "lua_element_borrow.hpp"]=] binding "${binding}")
    string(REPLACE [=[LuaType<Document>::push(L, ret, false);]=] [=[sharp_lua::push_element_ticket<Document>(L, sharp_lua::capture_element(ret));]=] binding "${binding}")
    string(REPLACE [=[		lua_pushstring(L, doc->GetId().c_str());
		LuaType<Document>::push(L, doc);]=] [=[		const auto ticket = sharp_lua::capture_element(doc);
		lua_pushstring(L, doc->GetId().c_str());
		sharp_lua::push_element_ticket<Document>(L, ticket);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/ContextDocumentsProxy.cpp" "${binding}"
        "dc21d18aa3bf6b03f925f244d42279a662337357042d91fe857e5d7dbb334776")

    sharp_read_pinned_rmlui_source("${baseline}/LuaEventListener.cpp"
        "3c8abb9ea7f1338e941e51a882e8136cae3d9bbf39afcd77c52a58e180a79ae0" binding)
    string(REPLACE [=[#include <RmlUi/Lua/LuaType.h>]=] [=[#include <RmlUi/Lua/LuaType.h>
#include "lua_element_borrow.hpp"]=] binding "${binding}")
    string(REPLACE [=[	auto* current_document = attached ? attached->GetOwnerDocument() : nullptr;
	lua_State* L = Interpreter::GetLuaState();]=] [=[	const auto attached_ticket = sharp_lua::capture_element(attached);
	auto* live = sharp::resolve_lua_element(attached_ticket.element, attached_ticket.generation);
	const auto document_ticket = sharp_lua::capture_element(live ? live->GetOwnerDocument() : nullptr);
	const int handler = luaFuncRef;
	if (!sharp::observe_lua_event(event))
		return;
	lua_State* L = Interpreter::GetLuaState();]=] binding "${binding}")
    string(REPLACE [=[	lua_rawgeti(L, -1, luaFuncRef);
	LuaType<Event>::push(L, &event, false);
	LuaType<Element>::push(L, attached, false);
	LuaType<Document>::push(L, current_document, false);]=] [=[	lua_rawgeti(L, -1, handler);
	LuaType<Event>::push(L, &event, false);
	sharp_lua::push_element_ticket<Element>(L, attached_ticket);
	sharp_lua::push_element_ticket<Document>(L, document_ticket);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/LuaEventListener.cpp" "${binding}"
        "e28faa3a9c97c01acb508c1c5493b1130524aaa61214dee46de6344d07cfd887")

    sharp_read_pinned_rmlui_source("${baseline}/Event.cpp"
        "bde46886ddd524a0bb1c4a746671ee7d8efc3bc3ed7d309911f463fba7c3a29c" binding)
    string(REPLACE [=[#include "EventParametersProxy.h"]=] [=[#include "EventParametersProxy.h"
#include "lua_element_borrow.hpp"]=] binding "${binding}")
    string(REPLACE [=[LuaType<Element>::push(L, ele, false);]=] [=[sharp_lua::push_element_ticket<Element>(L, sharp_lua::capture_element(ele));]=] binding "${binding}")
    string(REPLACE [=[LuaType<Element>::push(L, target, false);]=] [=[sharp_lua::push_element_ticket<Element>(L, sharp_lua::capture_element(target));]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Event.cpp" "${binding}"
        "ad9cd7d42bc27562c1569021cce01bc0a71d3437d2a134f9214331f058151627")
endfunction()
