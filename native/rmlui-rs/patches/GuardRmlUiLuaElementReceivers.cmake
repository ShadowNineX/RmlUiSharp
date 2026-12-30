# Recheck after argument conversion. The shared type guard keeps self at
# upvalue 2 for methods, while the property accessors retain it in slot 1.
function(sharp_lua_recheck_receiver type receiver index statement)
    string(REPLACE "\t${statement}"
        "\t${receiver} = LuaType<${type}>::check(L, ${index});\n\t${statement}" binding "${binding}")
    set(binding "${binding}" PARENT_SCOPE)
endfunction()

function(sharp_lua_guard_string_getter type receiver getter)
    set(before "\t${type}* ${receiver} = LuaType<${type}>::check(L, 1);\n\tRMLUI_CHECK_OBJ(${receiver});\n\tlua_pushstring(L, ${receiver}->${getter}().c_str());\n\treturn 1;")
    set(after "\treturn sharp_lua::read_element_string<${type}>(L, [](${type}& value) { return value.${getter}(); });")
    string(REPLACE "${before}" "${after}" binding "${binding}")
    set(binding "${binding}" PARENT_SCOPE)
endfunction()

function(sharp_lua_guard_selection type)
    string(REPLACE "int ${type}GetSelection(lua_State* L, ${type}* obj)"
        "int ${type}GetSelection(lua_State* L, ${type}* /*obj*/)" binding "${binding}")
    string(REPLACE [=[	int selection_start = 0, selection_end = 0;
	String selected_text;
	obj->GetSelection(&selection_start, &selection_end, &selected_text);
	PushIndex(L, selection_start);
	PushIndex(L, selection_end);
	lua_pushstring(L, selected_text.c_str());
	return 3;]=] "\treturn sharp_lua::read_element_selection<${type}>(L);" binding "${binding}")
    sharp_lua_recheck_receiver(${type} obj "lua_upvalueindex(2)" "obj->SetSelectionRange(start, end);")
    set(binding "${binding}" PARENT_SCOPE)
endfunction()

# Consume the ownership pass without rewriting its output on every configure.
function(sharp_guard_rmlui_lua_element_receivers source ownership output)
    file(MAKE_DIRECTORY "${output}/Elements")

    sharp_read_pinned_rmlui_source("${ownership}/Element.cpp"
        "3ea679a7d87233caea268f7fb8f112c3f3401ff4e49b35327f93c45a27f6386f" binding)
    string(REPLACE [=[#include <RmlUi/Lua/Utilities.h>]=] [=[#include <RmlUi/Lua/Utilities.h>
#include "lua_element_reads.hpp"]=] binding "${binding}")
    string(REPLACE [=[int ElementGetAttribute(lua_State* L, Element* obj)
{
	const char* name = luaL_checkstring(L, 1);
	obj = sharp_lua::require_element(L, sharp_lua::check_element_ticket(L, lua_upvalueindex(2)));
	Variant* var = obj->GetAttribute(name);
	PushVariant(L, var);
	return 1;]=] [=[int ElementGetAttribute(lua_State* L, Element* /*obj*/)
{
	const char* name = luaL_checkstring(L, 1);
	return sharp_lua::read_element_attribute(L, name);]=] binding "${binding}")
    string(REPLACE [=[	String classnames = ele->GetClassNames();
	lua_pushstring(L, classnames.c_str());]=] [=[	lua_pushstring(L, ele->GetClassNames().c_str());]=] binding "${binding}")
    foreach(getter GetClassNames GetId GetInnerRML GetTagName)
        sharp_lua_guard_string_getter(Element ele ${getter})
    endforeach()
    sharp_write_guarded_rmlui_source("${output}/Element.cpp" "${binding}"
        "580ece176ab43579ce3d5dc34b232a8a98d52b1600d0393bd14b063ffdd99773")

    sharp_read_pinned_rmlui_source("${ownership}/Document.cpp"
        "5267efcb25cf3f32466bdca47186d4d4cff6da0aae0703e8389b813bd7e752d0" binding)
    string(REPLACE [=[#include <RmlUi/Lua/Utilities.h>]=] [=[#include <RmlUi/Lua/Utilities.h>
#include "lua_element_reads.hpp"]=] binding "${binding}")
    sharp_lua_guard_string_getter(Document doc GetTitle)
    sharp_lua_recheck_receiver(Document doc 1 "doc->SetTitle(title);")
    string(REPLACE [=[		obj->Show(modal]=] [=[		obj = LuaType<Document>::check(L, lua_upvalueindex(2));
		obj->Show(modal]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Document.cpp" "${binding}"
        "730757de56a6c9681043dbba2d9e8c65204c4461ca699d5479df81e0b8cffa1c")

    sharp_read_pinned_rmlui_source("${ownership}/Elements/ElementFormControlSelect.cpp"
        "08474c81a43cdd111768465a23783ce7477fa3ba082be3abfd9e781762c62800" binding)
    sharp_lua_recheck_receiver(ElementFormControlSelect obj "lua_upvalueindex(2)" "int index = obj->Add(rml, value, before);")
    sharp_lua_recheck_receiver(ElementFormControlSelect obj "lua_upvalueindex(2)" "obj->Remove(index);")
    sharp_write_guarded_rmlui_source("${output}/Elements/ElementFormControlSelect.cpp" "${binding}"
        "214d549fa6245413e3f264fc0c675bfeec295f2c1312a74ef019a21c5469643d")

    sharp_read_pinned_rmlui_source("${source}/ElementText.cpp"
        "f1843c4b20e7aca1daa354c06b0c2abdf21c94f19142dfee9f5f2e9419b6edb5" binding)
    string(REPLACE [=[#include <RmlUi/Lua/Utilities.h>]=] [=[#include <RmlUi/Lua/Utilities.h>
#include "lua_element_reads.hpp"]=] binding "${binding}")
    sharp_lua_guard_string_getter(ElementText obj GetText)
    sharp_lua_recheck_receiver(ElementText obj 1 "obj->SetText(text);")
    sharp_write_guarded_rmlui_source("${output}/ElementText.cpp" "${binding}"
        "8a3faffd7972bc6c933cd4a3a110b78a90a37f53a042640b50d0b9905122a105")

    sharp_read_pinned_rmlui_source("${source}/Elements/ElementForm.cpp"
        "c66c1cc34ec70035d7ca84cf7c5881db44d78944026de30c1e695f963a0c1391" binding)
    sharp_lua_recheck_receiver(ElementForm obj "lua_upvalueindex(2)" "obj->Submit(name, value);")
    sharp_write_guarded_rmlui_source("${output}/Elements/ElementForm.cpp" "${binding}"
        "6909fbda670c175f2d99976cd7d00ee2468e36f42b6c4e1b3e0f0e3052962022")

    sharp_read_pinned_rmlui_source("${source}/Elements/ElementFormControl.cpp"
        "a4d14d5cc96b3267f132c73dceee9d79dd6e7b32c12f9de997a7d1dd9dc641cf" binding)
    string(REPLACE [=[#include <RmlUi/Lua/Utilities.h>]=] [=[#include <RmlUi/Lua/Utilities.h>
#include "lua_element_reads.hpp"]=] binding "${binding}")
    sharp_lua_guard_string_getter(ElementFormControl efc GetName)
    sharp_lua_guard_string_getter(ElementFormControl efc GetValue)
    sharp_lua_recheck_receiver(ElementFormControl efc 1 "efc->SetName(name);")
    sharp_lua_recheck_receiver(ElementFormControl efc 1 "efc->SetValue(value);")
    sharp_write_guarded_rmlui_source("${output}/Elements/ElementFormControl.cpp" "${binding}"
        "36d9bf8056f03e1a641e8f1699e3181bc3620c9619eb31242df966087b0b91d2")

    sharp_read_pinned_rmlui_source("${source}/Elements/ElementFormControlInput.cpp"
        "973ff2e1ab3d629fd3912819136a758c5ee0d9c0b4bcf2bd1d327283892d8e8d" binding)
    string(REPLACE [=[#include <RmlUi/Lua/Utilities.h>]=] [=[#include <RmlUi/Lua/Utilities.h>
#include "lua_element_reads.hpp"]=] binding "${binding}")
    sharp_lua_guard_selection(ElementFormControlInput)
    foreach(name maxlength size max min step)
        sharp_lua_recheck_receiver(ElementFormControlInput obj 1 "obj->SetAttribute(\"${name}\", ${name});")
    endforeach()
    sharp_write_guarded_rmlui_source("${output}/Elements/ElementFormControlInput.cpp" "${binding}"
        "dc6ad44a5ee4ac1102a488968fa49919f554c720c674548d83fac70600c01475")

    sharp_read_pinned_rmlui_source("${source}/Elements/ElementFormControlTextArea.cpp"
        "d2b1eebc6b2b854583a2acaf187cbd0d23af7dbc9f5a2e0cd5d018d1b3b68557" binding)
    string(REPLACE [=[#include <RmlUi/Lua/Utilities.h>]=] [=[#include <RmlUi/Lua/Utilities.h>
#include "lua_element_reads.hpp"]=] binding "${binding}")
    sharp_lua_guard_selection(ElementFormControlTextArea)
    sharp_lua_recheck_receiver(ElementFormControlTextArea obj 1 "obj->SetNumColumns(cols);")
    sharp_lua_recheck_receiver(ElementFormControlTextArea obj 1 "obj->SetMaxLength(ml);")
    sharp_lua_recheck_receiver(ElementFormControlTextArea obj 1 "obj->SetNumRows(rows);")
    sharp_write_guarded_rmlui_source("${output}/Elements/ElementFormControlTextArea.cpp" "${binding}"
        "373ef5e7fd24698fbbcd905d21de6e38ebc0f9c81d33c92a31fb34bf9e201e39")

    sharp_read_pinned_rmlui_source("${source}/Elements/ElementTabSet.cpp"
        "54e92eb8877b9ce75392593b71f2ff49f8d30dbf2ba7e07092c8ae837084b634" binding)
    sharp_lua_recheck_receiver(ElementTabSet obj "lua_upvalueindex(2)" "obj->SetPanel(index, rml);")
    sharp_lua_recheck_receiver(ElementTabSet obj "lua_upvalueindex(2)" "obj->SetTab(index, rml);")
    sharp_lua_recheck_receiver(ElementTabSet obj 1 "obj->SetActiveTab(tab);")
    sharp_write_guarded_rmlui_source("${output}/Elements/ElementTabSet.cpp" "${binding}"
        "f54a288efed7c0817768549180b7b809128e13d9b292a2f1f27865d88f7b0ebb")

    sharp_read_pinned_rmlui_source("${ownership}/Context.cpp"
        "5586675896ed55e415d870427faf7a4bbca0e1f59c610207d6346c04dc657055" binding)
    string(REPLACE [=[	int type = lua_type(L, 2);
	if (type == LUA_TFUNCTION)
	{
		if (element)
			element->AddEventListener(evt, new LuaEventListener(L, 2, element), capturephase);
		else
			obj->AddEventListener(evt, new LuaEventListener(L, 2, nullptr), capturephase);
	}
	else if (type == LUA_TSTRING)
	{
		if (element)
			element->AddEventListener(evt, new LuaEventListener(luaL_checkstring(L, 2), element), capturephase);
		else
			obj->AddEventListener(evt, new LuaEventListener(luaL_checkstring(L, 2), nullptr), capturephase);
	}
	else
	{
		Log::Message(Log::LT_WARNING, "Lua Context:AddEventLisener's 2nd argument can only be a Lua function or a string, you passed in a %s",
			lua_typename(L, type));
	}]=] [=[	const auto target = sharp_lua::capture_element(element);
	LuaEventListener* listener = nullptr;
	int type = lua_type(L, 2);
	if (type == LUA_TFUNCTION)
		listener = new LuaEventListener(L, 2, element);
	else if (type == LUA_TSTRING)
		listener = new LuaEventListener(luaL_checkstring(L, 2), element);
	else
	{
		Log::Message(Log::LT_WARNING, "Lua Context:AddEventLisener's 2nd argument can only be a Lua function or a string, you passed in a %s",
			lua_typename(L, type));
		return 0;
	}

	// Compiling or registering the listener can trigger Lua finalizers.
	if (!target.element)
		obj->AddEventListener(evt, listener, capturephase);
	else if (auto* live = sharp::resolve_lua_element(target.element, target.generation))
		live->AddEventListener(evt, listener, capturephase);
	else
	{
		delete listener;
		return luaL_error(L, "RmlUi element has expired");
	}]=] binding "${binding}")
    string(REPLACE [=[#include "Context.h"]=] [=[#include "Context.h"
#include "lua_registered_tags.hpp"]=] binding "${binding}")
    string(REPLACE [=[	lua_pushboolean(L, obj->Update());]=] [=[	// A tag instancer can run while Context::Update iterates its data models.
	if (sharp_lua::lua_tag_instancer_depth)
		return luaL_error(L, "Cannot update an RmlUi context during Lua element instancing");
	lua_pushboolean(L, obj->Update());]=] binding "${binding}")
    string(REPLACE [=[	Vector2i* dim = LuaType<Vector2i>::check(L, 2);
	cont->SetDimensions(*dim);]=] [=[	Vector2i* dim = LuaType<Vector2i>::check(L, 2);
	if (!dim)
		return luaL_argerror(L, 2, "live Vector2i required");
	cont->SetDimensions(*dim);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Context.cpp" "${binding}"
        "aed2996ebfa54b1cffb4f8212c6f5613b7157b0c81c2c4b067aec5a7f465aad2")

    sharp_read_pinned_rmlui_source("${ownership}/ContextDocumentsProxy.cpp"
        "dc21d18aa3bf6b03f925f244d42279a662337357042d91fe857e5d7dbb334776" binding)
    string(REPLACE [=[#include "ContextDocumentsProxy.h"]=] [=[#include "ContextDocumentsProxy.h"
#include "lua_element_proxy.hpp"]=] binding "${binding}")
    string(REPLACE [=[	static int next(lua_State* L)
	{]=] [=[	static int next(lua_State* L)
	{
		auto* key = sharp_lua::ProxyStorage<sharp_lua::ProxyValue>::create(L);]=] binding "${binding}")
    string(REPLACE [=[		lua_pushstring(L, doc->GetId().c_str());]=] [=[		bool failed = false;
		try {
			key->text = doc->GetId();
		} catch (...) {
			failed = true;
		}
		if (failed)
			return luaL_error(L, "Could not read the RmlUi document ID");
		lua_pushstring(L, key->text.c_str());]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/ContextDocumentsProxy.cpp" "${binding}"
        "a8bc0909f62cf6dff7330df7a6d20b97f5a92443e5f8b83c184afbfe8599458e")
endfunction()
