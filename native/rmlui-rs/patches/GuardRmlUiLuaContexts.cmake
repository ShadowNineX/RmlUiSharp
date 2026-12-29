# Guard Context userdata and retained document collection owners in the pinned Lua bindings.
function(sharp_guard_rmlui_lua_contexts source output)
    sharp_read_pinned_rmlui_source("${source}/Context.cpp"
        "9c09ff9defc5a0d720923c3afed950c229d5d68c62b82899e7d480c24578f5d6" binding)
    string(REPLACE [=[#include "Context.h"]=] [=[#include "Context.h"
#include "lua_context_tracking.hpp"]=] binding "${binding}")
    string(REPLACE [=[template <>
void ExtraInit<Context>(lua_State* /*L*/, int /*metatable_index*/)
{
	return;
}]=] [=[template <>
void ExtraInit<Context>(lua_State* L, int metatable_index)
{
	// Native contexts are always borrowed by Lua. A userdata does not release the context.
	lua_pushcfunction(L, [](lua_State*) { return 0; });
	lua_setfield(L, metatable_index, "__gc");
	lua_pushcfunction(L, sharp_lua::equal_contexts);
	lua_setfield(L, metatable_index, "__eq");
}]=] binding "${binding}")
    string(REPLACE [=[	Context* cont = LuaType<Context>::check(L, 1);
	RMLUI_CHECK_OBJ(cont);
	ContextDocumentsProxy* cdp = new ContextDocumentsProxy();
	cdp->owner = cont;
	LuaType<ContextDocumentsProxy>::push(L, cdp, true); // does get garbage collected (deleted)]=] [=[	LuaType<Context>::check(L, 1);
	auto* proxy = new ContextDocumentsProxy();
	const int index = LuaType<ContextDocumentsProxy>::push(L, proxy, true);
	sharp_lua::set_document_collection_owner(L, index, 1);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Context.cpp" "${binding}"
        "292fabe2502bb41397f9a00f4d61df02b63f1486d28f11b5af7f0ef1c95391d2")

    sharp_read_pinned_rmlui_source("${source}/ContextDocumentsProxy.cpp"
        "2b50155e10591b3521c40ce81ed128b4df42132c65f52f7a88236950fa2470a6" binding)
    string(REPLACE [=[#include "ContextDocumentsProxy.h"]=] [=[#include "ContextDocumentsProxy.h"
#include "lua_context_tracking.hpp"]=] binding "${binding}")
    string(REPLACE [=[ContextDocumentsProxy* proxy = LuaType<ContextDocumentsProxy>::check(L, 1);]=] [=[auto* owner = sharp_lua::check_document_collection_owner(L, 1);]=] binding "${binding}")
    string(REPLACE [=[ContextDocumentsProxy* obj = LuaType<ContextDocumentsProxy>::check(L, 1);]=] [=[auto* owner = sharp_lua::check_document_collection_owner(L, 1);]=] binding "${binding}")
    string(REPLACE [=[proxy->owner->GetDocument]=] [=[owner->GetDocument]=] binding "${binding}")
    string(REPLACE [=[obj->owner->GetNumDocuments]=] [=[owner->GetNumDocuments]=] binding "${binding}")
    string(REPLACE [=[obj->owner->GetDocument]=] [=[owner->GetDocument]=] binding "${binding}")
    string(REPLACE [=[int ContextDocumentsProxy__pairs(lua_State* L)
{
	ContextDocumentsProxyPairs::constructor(L);]=] [=[int ContextDocumentsProxy__pairs(lua_State* L)
{
	sharp_lua::check_document_collection_owner(L, 1);
	ContextDocumentsProxyPairs::constructor(L);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/ContextDocumentsProxy.cpp" "${binding}"
        "ad876e8cdda60c10ff41733d7c48388ac9d3ddaeb833b433c1e3760d4c2f1892")

    sharp_read_pinned_rmlui_source("${source}/Document.cpp"
        "65ed4f763364e6d3fd45a180f6d90723b39d211f29d7127b5da367c867d64f21" binding)
    string(REPLACE [=[#include "Document.h"]=] [=[#include "Document.h"
#include "lua_context_tracking.hpp"]=] binding "${binding}")
    string(REPLACE [=[int DocumentGetAttrcontext(lua_State* L)
{]=] [=[int DocumentGetAttrcontext(lua_State* L)
{
	sharp_lua::require_active_context_interpreter(L);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Document.cpp" "${binding}"
        "43f5806fc250e219affc8c86c04226754bf63cf6d1cafbd8120f8b5d573ec369")

    sharp_read_pinned_rmlui_source("${source}/Interpreter.cpp"
        "78298ef69eaa5a9edda362b8f4ea0869ac15bf37575ab0ad69b2b5350819f126" binding)
    string(REPLACE [=[	size_t size = file_interface->Length(handle);
	if (size == 0)
	{
		Log::Message(Log::LT_WARNING, "LoadFile: File is 0 bytes in size: %s", file.c_str());
		return false;
	}
	UniquePtr<char[]> file_contents(new char[size]);
	file_interface->Read(file_contents.get(), size, handle);
	file_interface->Close(handle);]=] [=[	size_t size;
	UniquePtr<char[]> file_contents;
	{
		// Close on every exit, including an empty stream or a failed allocation.
		struct FileGuard {
			FileInterface* files;
			FileHandle handle;
			~FileGuard() { files->Close(handle); }
		} guard{file_interface, handle};

		size = file_interface->Length(handle);
		if (size == 0)
		{
			Log::Message(Log::LT_WARNING, "LoadFile: File is 0 bytes in size: %s", file.c_str());
			return false;
		}
		file_contents.reset(new char[size]);
		if (file_interface->Read(file_contents.get(), size, handle) != size)
		{
			Log::Message(Log::LT_WARNING, "LoadFile: Incomplete read: %s", file.c_str());
			return false;
		}
	}]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Interpreter.cpp" "${binding}"
        "1665602b24aa46dfb08e8cbdfa44996bf8d5740635af61c7f1fb1c9fd1270d2b")

    sharp_read_pinned_rmlui_source("${source}/LuaEventListener.cpp"
        "4ec7773a518732344af0fdc02ea88d6ca78ecae3bb8a9b2ab908776fa5e3c550" binding)
    string(REPLACE [=[#include "LuaEventListener.h"]=] [=[#include "LuaEventListener.h"
#include "lua_event_borrow.hpp"]=] binding "${binding}")
    # Both the string and function constructors cache a document that may later change.
    string(REPLACE [=[	if (element)
		owner_document = element->GetOwnerDocument();
	else
		owner_document = nullptr;
]=] [=[]=] binding "${binding}")
    string(REPLACE [=[	// not sure if this is the right place to do this, but if the element we are attached to isn't a document, then
	// the 'owner_document' variable will be nullptr, because element->ower_document hasn't been set on the construction. We should
	// correct that
	if (!owner_document && attached)
		owner_document = attached->GetOwnerDocument();]=] [=[	// The listener can survive removal and reinsertion of the element's subtree.
	auto* current_document = attached ? attached->GetOwnerDocument() : nullptr;]=] binding "${binding}")
    string(REPLACE [=[	LuaType<Document>::push(L, owner_document, false);]=] [=[	LuaType<Document>::push(L, current_document, false);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/LuaEventListener.cpp" "${binding}"
        "3c8abb9ea7f1338e941e51a882e8136cae3d9bbf39afcd77c52a58e180a79ae0")

    sharp_read_pinned_rmlui_source("${source}/LuaPlugin.cpp"
        "639c38eb6d04494524e6bc0d6d275a20913443aa27fae630f8d6e7ba65e4d8f4" binding)
    string(REPLACE [=[#include "LuaPlugin.h"]=] [=[#include "LuaPlugin.h"
#include "lua_context_tracking.hpp"
#include "lua_event_borrow.hpp"]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/LuaPlugin.cpp" "${binding}"
        "0f82baababcefb7d5482a3437863a91a6376a9313b74dcffdfe1a8a481e909bb")

    sharp_read_pinned_rmlui_source("${source}/RmlUi.cpp"
        "06213ea8b4a2fcc6380809e18a3150af88b78746211b97eb567291513113d917" binding)
    string(REPLACE [=[#include "RmlUi.h"]=] [=[#include "RmlUi.h"
#include "lua_context_tracking.hpp"]=] binding "${binding}")
    string(REPLACE [=[int LuaRmlUiCreateContext(lua_State* L, LuaRmlUi* /*obj*/)
{]=] [=[int LuaRmlUiCreateContext(lua_State* L, LuaRmlUi* /*obj*/)
{
	sharp_lua::require_active_context_interpreter(L);]=] binding "${binding}")
    string(REPLACE [=[int LuaRmlUiGetAttrcontexts(lua_State* L)
{]=] [=[int LuaRmlUiGetAttrcontexts(lua_State* L)
{
	sharp_lua::require_active_context_interpreter(L);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/RmlUi.cpp" "${binding}"
        "e9d2fbfef4d3d7fa4a2fdc636be4e1c084ef2a9cb5f207411aa53e2bc52ad05e")

    sharp_read_pinned_rmlui_source("${source}/RmlUiContextsProxy.cpp"
        "9860c21f8113735a78ea538210d38006dc519adb0e617e1681e2173e4274321f" binding)
    string(REPLACE [=[#include "RmlUiContextsProxy.h"]=] [=[#include "RmlUiContextsProxy.h"
#include "lua_context_tracking.hpp"]=] binding "${binding}")
    string(REPLACE [=[int RmlUiContextsProxy__index(lua_State* L)
{]=] [=[int RmlUiContextsProxy__index(lua_State* L)
{
	sharp_lua::require_active_context_interpreter(L);]=] binding "${binding}")
    string(REPLACE [=[int RmlUiContextsProxy__pairs(lua_State* L)
{]=] [=[int RmlUiContextsProxy__pairs(lua_State* L)
{
	sharp_lua::require_active_context_interpreter(L);]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/RmlUiContextsProxy.cpp" "${binding}"
        "14a3db41ef588664faee7a2cbc222e52c0cd1ccbe35d79c33c0ac2e998460d06")
endfunction()
