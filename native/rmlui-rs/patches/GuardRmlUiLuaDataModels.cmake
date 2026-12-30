# Guard Lua aliases and nested table proxies against native model removal.
function(sharp_guard_rmlui_lua_data_models source output)
    sharp_read_pinned_rmlui_source("${source}"
        "8604f94406aa1fd8a9c89f87a349dc40fe92f6d97274cc730ad9798b4edde639" bindings)

    string(REPLACE [=[#include <RmlUi/Core/Context.h>
#include <RmlUi/Core/DataModelHandle.h>
#include <RmlUi/Core/DataVariable.h>
#include <RmlUi/Lua/Utilities.h>]=] [=[#include <RmlUi/Core/Context.h>
#include <RmlUi/Core/Core.h>
#include <RmlUi/Core/DataModelHandle.h>
#include <RmlUi/Core/DataVariable.h>
#include <RmlUi/Core/Plugin.h>
#include <RmlUi/Lua/Interpreter.h>
#include <RmlUi/Lua/Utilities.h>
#include <new>
#include <utility>]=] bindings "${bindings}")

    string(REPLACE [=[	DataModelConstructor constructor;
	DataModelHandle handle;
	lua_State* L;
	LuaObjectDef* objectDef;
	int model_ref = LUA_NOREF;]=] [=[	DataModelConstructor constructor;
	DataModelHandle handle;
	lua_State* native_state = nullptr;
	LuaObjectDef* objectDef = nullptr;
	Context* context = nullptr;
	String* name = nullptr;
	LuaDataModel* next = nullptr;
	int owner_ref = LUA_NOREF;
	int model_ref = LUA_NOREF;]=] bindings "${bindings}")

    string(REPLACE [=[	struct LuaDataModel* model;
};

void PushValue]=] [=[	struct LuaDataModel* model;
};

static LuaDataModel* tracked_models = nullptr;
static bool model_lifetime_registered = false;

// Keep the value on top of the stack as part of this userdata's lifetime.
static void KeepUserdataOwner(lua_State* L)
{
	lua_newtable(L);
	lua_insert(L, -2);
	lua_rawseti(L, -2, 1);
#if LUA_VERSION_NUM < 502
	lua_setfenv(L, -2);
#else
	lua_setuservalue(L, -2);
#endif
}

static void CollectRetiredModels(lua_State* L)
{
	for (auto** link = &tracked_models; *link;)
	{
		auto* model = *link;
		if (model->context || model->native_access_depth != 0)
		{
			link = &model->next;
			continue;
		}

		*link = model->next;
		model->next = nullptr;
		luaL_unref(L, LUA_REGISTRYINDEX, model->valuestore_ref);
		luaL_unref(L, LUA_REGISTRYINDEX, model->tablestore_ref);
		luaL_unref(L, LUA_REGISTRYINDEX, model->keystore_ref);
		model->valuestore_ref = model->tablestore_ref = model->keystore_ref = LUA_NOREF;
		const int owner_ref = model->owner_ref;
		model->owner_ref = LUA_NOREF;
		luaL_unref(L, LUA_REGISTRYINDEX, owner_ref);
	}
}

class LuaDataModelLifetime final : public Plugin
{
public:
	int GetEventClasses() override { return EVT_BASIC | EVT_DATA_MODEL; }
	void OnDataModelDestroy(Context* context, const String& name) override
	{
		for (auto* model = tracked_models; model; model = model->next)
		{
			if (model->context != context || *model->name != name)
				continue;

			// RmlUi still owns the dying model. Do not run Lua or release backing storage here.
			model->context = nullptr;
			model->handle = DataModelHandle();
			model->constructor = DataModelConstructor();
		}
	}
	void OnShutdown() override
	{
		// The lifetime plugin is registered after Lua. RmlUi has already destroyed all contexts.
		if (auto* L = Interpreter::GetLuaState())
			CollectRetiredModels(L);
		model_lifetime_registered = false;
	}
};

static LuaDataModelLifetime model_lifetime;

static int ClosedDataModel(lua_State* L)
{
	CollectRetiredModels(L);
	return luaL_error(L, "DataModel closed");
}

static int LuaDataModelGc(lua_State* L)
{
	auto* model = static_cast<LuaDataModel*>(lua_touserdata(L, 1));
	if (model->owner_ref != LUA_NOREF)
		return 0;
	delete model->objectDef;
	model->objectDef = nullptr;
	delete model->name;
	model->name = nullptr;
	return 0;
}

void PushValue]=] bindings "${bindings}")

    string(REPLACE [=[static int TableProxyGet(lua_State* L)
{
	// 1 = table proxy, 2 = key
	struct TableProxy* proxy = (struct TableProxy*)lua_touserdata(L, 1);
]=] [=[static int TableProxyGet(lua_State* L)
{
	// 1 = table proxy, 2 = key
	struct TableProxy* proxy = (struct TableProxy*)lua_touserdata(L, 1);
	if (!proxy->model->context)
		return ClosedDataModel(L);
]=] bindings "${bindings}")

    string(REPLACE [=[	struct TableProxy* value_proxy = ToTableProxy(L, 3);
	if (value_proxy != nullptr)
	{
		PushValue(proxy->model, value_proxy->table_ref);]=] [=[	if (!proxy->model->context)
		return ClosedDataModel(L);

	struct TableProxy* value_proxy = ToTableProxy(L, 3);
	if (value_proxy != nullptr)
	{
		if (!value_proxy->model->context)
			return ClosedDataModel(L);
		PushValue(proxy->model, value_proxy->table_ref);]=] bindings "${bindings}")

    string(REPLACE [=[static int TableProxyGc(lua_State* L)
{
	struct TableProxy* proxy = (struct TableProxy*)lua_touserdata(L, 1);
]=] [=[static int TableProxyGc(lua_State* L)
{
	struct TableProxy* proxy = (struct TableProxy*)lua_touserdata(L, 1);
	if (!proxy->model->context)
		return 0;
]=] bindings "${bindings}")

    string(REPLACE [=[	proxy->table_ref = table_ref;
	proxy->key_ref = key_ref;

	if (luaL_newmetatable(L, RMLTABLEPROXY))]=] [=[	proxy->table_ref = table_ref;
	proxy->key_ref = key_ref;
	lua_rawgeti(L, LUA_REGISTRYINDEX, model->owner_ref);
	KeepUserdataOwner(L);

	if (luaL_newmetatable(L, RMLTABLEPROXY))]=] bindings "${bindings}")

    string(REPLACE [=[	// -1 = value, -2 = key
	lua_State* L = model->L;

	struct TableProxy* value_proxy = ToTableProxy(L, -1);
	if (value_proxy != nullptr)
	{
		lua_pop(L, 1);
		PushValue(model, value_proxy->table_ref);]=] [=[	// -1 = value, -2 = key
	lua_State* L = model->L;

	struct TableProxy* value_proxy = ToTableProxy(L, -1);
	if (value_proxy != nullptr)
	{
		if (!value_proxy->model->context)
		{
			ClosedDataModel(L);
			return;
		}
		lua_pop(L, 1);
		PushValue(model, value_proxy->table_ref);]=] bindings "${bindings}")

    string(REPLACE [=[	lua_pushvalue(L, 3);
	struct TableProxy* value_proxy = ToTableProxy(L, -1);
	if (value_proxy != nullptr)
	{
		lua_pop(L, 1);
		PushValue(model, value_proxy->table_ref);]=] [=[	lua_pushvalue(L, 3);
	struct TableProxy* value_proxy = ToTableProxy(L, -1);
	if (value_proxy != nullptr)
	{
		if (!value_proxy->model->context)
			return ClosedDataModel(L);
		lua_pop(L, 1);
		PushValue(model, value_proxy->table_ref);]=] bindings "${bindings}")

    string(REPLACE [=[	if (model->model_ref == LUA_NOREF)
	{
		luaL_error(L, "DataModel closed");
		return 0;
	}]=] [=[	if (!model->context)
		return ClosedDataModel(L);]=] bindings "${bindings}")

    string(FIND "${bindings}" "void PushDataModelsTable(lua_State* L)" suffix)
    string(SUBSTRING "${bindings}" 0 "${suffix}" bindings)
    string(APPEND bindings [=[bool OpenLuaDataModel(lua_State* L, Context* context, int name_index, int table_index)
{
	String name = luaL_checkstring(L, name_index);
	luaL_checktype(L, table_index, LUA_TTABLE);

	if (!model_lifetime_registered)
	{
		RegisterPlugin(&model_lifetime);
		model_lifetime_registered = true;
	}
	CollectRetiredModels(L);

	DataModelConstructor constructor = context->CreateDataModel(name);
	if (!constructor)
	{
		constructor = context->GetDataModel(name);
		if (!constructor)
			return false;
	}

	auto* model = new (lua_newuserdata(L, sizeof(LuaDataModel))) LuaDataModel;
	model->native_state = native_state;
	model->constructor = constructor;
	model->handle = constructor.GetModelHandle();

	if (luaL_newmetatable(L, RMLDATAMODEL))
	{
		luaL_Reg l[] = {
			{"__index", lDataModelGet},
			{"__newindex", lDataModelSet},
			{"__gc", LuaDataModelGc},
			{nullptr, nullptr},
		};
		luaL_setfuncs(L, l, 0);
	}
	lua_setmetatable(L, -2);

	model->name = new String(std::move(name));
	lua_pushvalue(L, -1);
	model->owner_ref = luaL_ref(L, LUA_REGISTRYINDEX);
	model->context = context;
	model->next = tracked_models;
	tracked_models = model;
	model->objectDef = new LuaObjectDef(model);

	lua_newtable(L);
	lua_pushvalue(L, -2);
	model->model_ref = luaL_ref(L, -2);
	model->valuestore_ref = luaL_ref(L, LUA_REGISTRYINDEX);

	lua_newtable(L);
	lua_newtable(L);
	lua_rawseti(L, -2, model->model_ref);
	model->tablestore_ref = luaL_ref(L, LUA_REGISTRYINDEX);

	lua_newtable(L);
	model->keystore_ref = luaL_ref(L, LUA_REGISTRYINDEX);

	lua_pushnil(L);
	while (lua_next(L, table_index) != 0)
	{
		BindVariable(model);
		lua_pop(L, 1);
	}

	return true;
}

void CloseLuaDataModel(lua_State* L, Context* context, int name_index)
{
	const String name = luaL_checkstring(L, name_index);
	CollectRetiredModels(L);

	for (auto* model = tracked_models; model; model = model->next)
	{
		if (model->context != context || *model->name != name)
			continue;

		context->RemoveDataModel(name);
		CollectRetiredModels(L);
		return;
	}
}

} // namespace Lua
} // namespace Rml
]=])

    string(REPLACE [=[	int owner_ref = LUA_NOREF;
	int model_ref]=] [=[	int owner_ref = LUA_NOREF;
	int native_access_depth = 0;
	int model_ref]=] bindings "${bindings}")

    string(REPLACE [=[static int ClosedDataModel(lua_State* L)
{
	CollectRetiredModels(L);
	return luaL_error(L, "DataModel closed");
}]=] [=[static int ClosedDataModel(lua_State* L)
{
	return luaL_error(L, "DataModel closed");
}

static lua_State* RequireActiveDataModelInterpreter(lua_State* L)
{
	auto* main = Interpreter::GetLuaState();
	// Coroutines share their registry. A detached host state has a different registry, even if a saved Context address was reused.
	if (!main || lua_topointer(main, LUA_REGISTRYINDEX) != lua_topointer(L, LUA_REGISTRYINDEX))
	{
		luaL_error(L, "RmlUi data model interpreter is no longer active");
		return nullptr;
	}
	return main;
}

static void CheckProxySource(lua_State* L, LuaDataModel* destination, const TableProxy* proxy)
{
	if (!proxy->model->context)
		ClosedDataModel(L);
	else if (proxy->model != destination)
		luaL_error(L, "Cannot assign a table proxy from another Lua data model");
}

static void RequireIdleModelRegistry(lua_State* L, Context* context)
{
	for (auto* model = tracked_models; model; model = model->next)
	{
		if (model->context == context && model->native_access_depth != 0)
			luaL_error(L, "Cannot change data models while RmlUi is evaluating a Lua data binding");
	}
}

struct NativeModelAccess
{
	LuaDataModel& model;
	explicit NativeModelAccess(LuaDataModel& model) : model(model) { ++model.native_access_depth; }
	~NativeModelAccess() { --model.native_access_depth; }
};

static int LookupTable(lua_State* L)
{
	lua_gettable(L, 1);
	return 1;
}

static int LengthOfTable(lua_State* L)
{
	lua_pushinteger(L, luaL_len(L, 1));
	return 1;
}

static bool EvaluateTableInNativeModel(lua_State* L, LuaDataModel* model, lua_CFunction function, int argument_count)
{
	lua_pushcfunction(L, function);
	lua_insert(L, -argument_count - 1);
	const NativeModelAccess access(*model);
	if (lua_pcall(L, argument_count, 1, 0) == LUA_OK && model->context)
		return true;
	lua_pop(L, 1);
	return false;
}]=] bindings "${bindings}")

    string(REPLACE [=[void PushValue(struct LuaDataModel* model, int ref)
{
	lua_State* L = model->L;
]=] [=[void PushValue(lua_State* L, struct LuaDataModel* model, int ref)
{
]=] bindings "${bindings}")

    string(REPLACE [=[PushValue(model, ]=] [=[PushValue(L, model, ]=] bindings "${bindings}")

    string(REPLACE [=[PushValue(proxy->model, ]=] [=[PushValue(L, proxy->model, ]=] bindings "${bindings}")

    string(REPLACE [=[void SetValue(struct LuaDataModel* model, int ref)
{
	// -1 = value
	lua_State* L = model->L;
]=] [=[void SetValue(lua_State* L, struct LuaDataModel* model, int ref)
{
	// -1 = value
]=] bindings "${bindings}")

    string(REPLACE [=[SetValue(model, ]=] [=[SetValue(L, model, ]=] bindings "${bindings}")

    string(REPLACE [=[SetValue(proxy->model, ]=] [=[SetValue(L, proxy->model, ]=] bindings "${bindings}")

    string(REPLACE [=[int ChildRef(struct LuaDataModel* model, int ref)
{
	// -1 = key
	lua_State* L = model->L;
]=] [=[int ChildRef(lua_State* L, struct LuaDataModel* model, int ref)
{
	// -1 = key
]=] bindings "${bindings}")

    string(REPLACE [=[ChildRef(model, ]=] [=[ChildRef(L, model, ]=] bindings "${bindings}")

    string(REPLACE [=[static struct TableProxy* NewTableProxy(struct LuaDataModel* model, int key_ref)]=] [=[static struct TableProxy* NewTableProxy(lua_State* L, struct LuaDataModel* model, int key_ref)]=] bindings "${bindings}")

    string(REPLACE [=[	// -1 = table
	lua_State* L = model->L;

	lua_rawgeti]=] [=[	// -1 = table
	lua_rawgeti]=] bindings "${bindings}")

    string(REPLACE [=[NewTableProxy(model, ]=] [=[NewTableProxy(L, model, ]=] bindings "${bindings}")

    string(REPLACE [=[NewTableProxy(proxy->model, ]=] [=[NewTableProxy(L, proxy->model, ]=] bindings "${bindings}")

    string(REPLACE [=[static void BindVariable(struct LuaDataModel* model)
{
	// -1 = value, -2 = key
	lua_State* L = model->L;]=] [=[static void BindVariable(lua_State* L, struct LuaDataModel* model)
{
	// -1 = value, -2 = key]=] bindings "${bindings}")

    string(REPLACE [=[BindVariable(model)]=] [=[BindVariable(L, model)]=] bindings "${bindings}")

    string(REPLACE [=[		if (!value_proxy->model->context)
		{
			ClosedDataModel(L);
			return;
		}
		lua_pop(L, 1);]=] [=[		CheckProxySource(L, model, value_proxy);
		lua_pop(L, 1);]=] bindings "${bindings}")

    string(REPLACE [=[		if (!value_proxy->model->context)
			return ClosedDataModel(L);
		PushValue(L, proxy->model, value_proxy->table_ref);]=] [=[		CheckProxySource(L, proxy->model, value_proxy);
		PushValue(L, value_proxy->model, value_proxy->table_ref);]=] bindings "${bindings}")

    string(REPLACE [=[		if (!value_proxy->model->context)
			return ClosedDataModel(L);
		lua_pop(L, 1);]=] [=[		CheckProxySource(L, model, value_proxy);
		lua_pop(L, 1);]=] bindings "${bindings}")

    string(REPLACE [=[		lua_gettable(L, -2);
		// -1 = value, -2 = table, -3 = tablestore entry]=] [=[		lua_gettable(L, -2);
		if (!proxy->model->context)
			return ClosedDataModel(L);
		// -1 = value, -2 = table, -3 = tablestore entry]=] bindings "${bindings}")

    string(REPLACE [=[	int size = (int)luaL_len(L, -1);
	lua_pop(L, 1);]=] [=[	if (!EvaluateTableInNativeModel(L, model, LengthOfTable, 1))
		return 0;
	int size = (int)lua_tointeger(L, -1);
	lua_pop(L, 1);]=] bindings "${bindings}")

    string(REPLACE [=[	lua_pushvalue(L, -1);
	// -1 = key, -2 = key, -3 = this table
	lua_gettable(L, -3);
	// -1 = value, -2 = key, -3 = this table]=] [=[	lua_pushvalue(L, -2);
	lua_pushvalue(L, -2);
	// -1 = key, -2 = proxy, -3 = key, -4 = this table
	if (!EvaluateTableInNativeModel(L, model, LookupTable, 2))
	{
		lua_pop(L, 2);
		return DataVariable{};
	}
	// -1 = value, -2 = key, -3 = this table]=] bindings "${bindings}")

    string(REPLACE [=[	if (!L)
		return false;]=] [=[	if (!L || !model->context)
		return false;]=] bindings "${bindings}")

    string(REPLACE [=[	if (!L || ref == LUA_REFNIL)
]=] [=[	if (!L || !model->context || ref == LUA_REFNIL)
]=] bindings "${bindings}")

    string(REPLACE [=[	if (!L)
		return 0;]=] [=[	if (!L || !model->context)
		return 0;]=] bindings "${bindings}")

    string(REPLACE [=[	if (!L)
		return DataVariable{};]=] [=[	if (!L || !model->context)
		return DataVariable{};]=] bindings "${bindings}")

    string(REPLACE [=[		model->constructor.BindEventCallback(key, [=](DataModelHandle, Event& event, const VariantList& varlist) {
			PushValue(L, model, ref);]=] [=[		model->constructor.BindEventCallback(key, [model, ref](DataModelHandle, Event& event, const VariantList& varlist) {
			auto* L = model->L;
			if (!model->context)
				return;
			// Capture endpoints before PushValue or luabind::invoke can run Lua finalizers.
			if (!sharp::observe_lua_event(event))
				return;
			const NativeModelAccess access(*model);
			PushValue(L, model, ref);]=] bindings "${bindings}")

    string(REPLACE [=[	String name = luaL_checkstring(L, name_index);
	luaL_checktype(L, table_index, LUA_TTABLE);

	if (!model_lifetime_registered)]=] [=[	auto* native_state = RequireActiveDataModelInterpreter(L);
	const char* requested_name = luaL_checkstring(L, name_index);
	luaL_checktype(L, table_index, LUA_TTABLE);
	RequireIdleModelRegistry(L, context);

	// A newly opened alias owns its own storage. Reject borrowed proxies before creating a native model.
	lua_pushnil(L);
	while (lua_next(L, table_index) != 0)
	{
		if (const auto* proxy = ToTableProxy(L, -1))
			CheckProxySource(L, nullptr, proxy);
		lua_pop(L, 1);
	}
	String name = requested_name;

	if (!model_lifetime_registered)]=] bindings "${bindings}")

    string(REPLACE [=[	const String name = luaL_checkstring(L, name_index);
	CollectRetiredModels(L);]=] [=[	RequireActiveDataModelInterpreter(L);
	RequireIdleModelRegistry(L, context);
	const String name = luaL_checkstring(L, name_index);
	CollectRetiredModels(L);]=] bindings "${bindings}")

    string(REPLACE [=[model->L;]=] [=[model->native_state;]=] bindings "${bindings}")

    string(REPLACE [=[#include <new>]=] [=[#include <limits>
#include <new>]=] bindings "${bindings}")

    string(REPLACE [=[	int native_access_depth = 0;
	int model_ref]=] [=[	int native_access_depth = 0;
	int next_value_ref = 1;
	int model_ref]=] bindings "${bindings}")

    string(REPLACE [=[void PushValue(lua_State* L, struct LuaDataModel* model, int ref)]=] [=[// Address maps retain their numeric IDs when an assignment sets a value to nil.
// Never use Lua's reusable registry references inside this model's value table.
static int StoreValueReference(lua_State* L, LuaDataModel* model, int table_index)
{
	if (model->next_value_ref == std::numeric_limits<int>::max())
		return luaL_error(L, "Lua data model has exhausted its value references");
	const int ref = model->next_value_ref++;
	lua_rawseti(L, table_index, ref);
	return ref;
}

void PushValue(lua_State* L, struct LuaDataModel* model, int ref)]=] bindings "${bindings}")

    string(REPLACE [=[// -1 = value, -2 = key

	if (lua_type(L, -1) == LUA_TTABLE)
		NewTableProxy(L, model, proxy->key_ref);]=] [=[// -1 = value, -2 = key

	const int required_refs = lua_type(L, -1) == LUA_TTABLE ? 2 : 1;
	if (model->next_value_ref > std::numeric_limits<int>::max() - required_refs)
	{
		lua_pop(L, 2);
		return DataVariable{};
	}

	if (lua_type(L, -1) == LUA_TTABLE)
		NewTableProxy(L, model, proxy->key_ref);]=] bindings "${bindings}")

    string(REPLACE [=[	child_ref = luaL_ref(L, -2);]=] [=[	child_ref = StoreValueReference(L, model, -2);]=] bindings "${bindings}")

    string(REPLACE [=[		child_ref = StoreValueReference(L, model, -2);]=] [=[		child_ref = StoreValueReference(L, proxy->model, -2);]=] bindings "${bindings}")

    string(REPLACE [=[		int child_ref = luaL_ref(L, -3);]=] [=[		int child_ref = StoreValueReference(L, proxy->model, -3);]=] bindings "${bindings}")

    string(REPLACE [=[	int table_ref = luaL_ref(L, -2);]=] [=[	int table_ref = StoreValueReference(L, model, -2);]=] bindings "${bindings}")

    string(REPLACE [=[	int ref = luaL_ref(L, -2);]=] [=[	int ref = StoreValueReference(L, model, -2);]=] bindings "${bindings}")

    string(REPLACE [=[	model->model_ref = luaL_ref(L, -2);]=] [=[	model->model_ref = StoreValueReference(L, model, -2);]=] bindings "${bindings}")

    string(REPLACE [=[#include "LuaDataModel.h"]=] [=[#include "LuaDataModel.h"
#include "lua_data_model_session.hpp"
#include "lua_event_borrow.hpp"]=] bindings "${bindings}")

    string(REPLACE [=[static lua_State* RequireActiveDataModelInterpreter(lua_State* L)
{
	auto* main = Interpreter::GetLuaState();
	// Coroutines share their registry. A detached host state has a different registry, even if a saved Context address was reused.
	if (!main || lua_topointer(main, LUA_REGISTRYINDEX) != lua_topointer(L, LUA_REGISTRYINDEX))
	{
		luaL_error(L, "RmlUi data model interpreter is no longer active");
		return nullptr;
	}
	return main;
}]=] [=[static lua_State* RequireActiveDataModelInterpreter(lua_State* L)
{
	if (auto* active = sharp_lua::active_data_model_interpreter(L))
		return active;

	luaL_error(L, "RmlUi data model interpreter is no longer active");
	return nullptr;
}]=] bindings "${bindings}")

    string(REPLACE [=[bool OpenLuaDataModel(lua_State* L, Context* context, int name_index, int table_index)]=] [=[// Keep the native name temporary out of Lua code that can raise a non-local error.
static DataModelConstructor GetOrCreateModel(Context* context, const char* requested_name)
{
	const String name(requested_name);
	if (auto constructor = context->CreateDataModel(name))
		return constructor;
	return context->GetDataModel(name);
}

bool OpenLuaDataModel(lua_State* L, Context* context, int name_index, int table_index)]=] bindings "${bindings}")

    string(REPLACE [=[	// A newly opened alias owns its own storage. Reject borrowed proxies before creating a native model.
	lua_pushnil(L);
	while (lua_next(L, table_index) != 0)
	{
		if (const auto* proxy = ToTableProxy(L, -1))
			CheckProxySource(L, nullptr, proxy);
		lua_pop(L, 1);
	}
	String name = requested_name;]=] [=[	// Validate the input before creating a native model. Reserve one reference for the model userdata.
	int remaining_refs = std::numeric_limits<int>::max() - 2;
	lua_pushnil(L);
	while (lua_next(L, table_index) != 0)
	{
		if (const auto* proxy = ToTableProxy(L, -1))
			CheckProxySource(L, nullptr, proxy);
		const int required_refs = lua_type(L, -1) == LUA_TTABLE ? 2 : 1;
		if (required_refs > remaining_refs)
		{
			luaL_error(L, "Lua data model has exhausted its value references");
			return false;
		}
		remaining_refs -= required_refs;
		lua_pop(L, 1);
	}]=] bindings "${bindings}")

    string(REPLACE [=[	DataModelConstructor constructor = context->CreateDataModel(name);
	if (!constructor)
	{
		constructor = context->GetDataModel(name);
		if (!constructor)
			return false;
	}]=] [=[	auto constructor = GetOrCreateModel(context, requested_name);
	if (!constructor)
		return false;]=] bindings "${bindings}")

    string(REPLACE [=[	model->name = new String(std::move(name));]=] [=[	model->name = new String(requested_name);]=] bindings "${bindings}")

    string(REPLACE [=[	const String name = luaL_checkstring(L, name_index);
	CollectRetiredModels(L);

	for (auto* model = tracked_models; model; model = model->next)
	{
		if (model->context != context || *model->name != name)
			continue;

		context->RemoveDataModel(name);]=] [=[	const char* requested_name = luaL_checkstring(L, name_index);
	CollectRetiredModels(L);

	for (auto* model = tracked_models; model; model = model->next)
	{
		if (model->context != context || *model->name != requested_name)
			continue;

		context->RemoveDataModel(*model->name);]=] bindings "${bindings}")

    string(REPLACE [=[#include <utility>]=] [=[#include <cmath>]=] bindings "${bindings}")

    string(REPLACE [=[class LuaObjectDef : public VariableDefinition]=] [=[struct NamedScalarInspection;
struct NamedPathWrite;

class LuaObjectDef : public VariableDefinition]=] bindings "${bindings}")

    string(REPLACE [=[protected:
	struct LuaDataModel* model;
};]=] [=[	bool SetNamed(DataVariable& variable, const Variant& value);
	bool SetNamedPath(DataVariable& variable, NamedPathWrite& request, const Variant& value);
	bool InspectNamed(DataVariable& variable, NamedScalarInspection& request, Variant& value);

protected:
	struct LuaDataModel* model;

private:
	bool named_write = false;
	NamedPathWrite* named_path_write = nullptr;
	NamedScalarInspection* named_inspection = nullptr;
};]=] bindings "${bindings}")

    string(REPLACE [=[bool LuaObjectDef::Get(void* ptr, Variant& variant)
{
	lua_State* L = model->native_state;
	if (!L || !model->context)
		return false;
	int ref = (int)(intptr_t)ptr;
	PushValue(L, model, ref);]=] [=[static bool InspectNamedScalar(lua_State* L, LuaDataModel* model, int ref, NamedScalarInspection& request, Variant& value);

bool LuaObjectDef::Get(void* ptr, Variant& variant)
{
	auto* inspection = named_inspection;
	named_inspection = nullptr;
	lua_State* L = model->native_state;
	if (!L || !model->context)
		return false;
	int ref = (int)(intptr_t)ptr;
	if (inspection)
		return InspectNamedScalar(L, model, ref, *inspection, variant);
	PushValue(L, model, ref);]=] bindings "${bindings}")

    string(REPLACE [=[bool LuaObjectDef::Set(void* ptr, const Variant& variant)
]=] [=[struct NamedScalarWrite {
	LuaDataModel* model;
	const Variant* value;
	int ref;
	bool written = false;
};

struct NamedModelOperation {
	lua_State* state;
	int (*run)(lua_State*, void*);
	void* request;
};

static thread_local NamedModelOperation* pending_named_operation = nullptr;

static int InvokeNamedModelOperation(lua_State* L)
{
	// Lua can retain a C function obtained through the debug library. Only the
	// current native operation can supply a request, and only once.
	if (!pending_named_operation || pending_named_operation->state != L)
		return 0;
	const auto& operation = *pending_named_operation;
	pending_named_operation = nullptr;
	return operation.run(L, operation.request);
}

static bool IsWritableLuaScalar(int type)
{
	return type == LUA_TBOOLEAN || type == LUA_TNUMBER || type == LUA_TSTRING;
}

static bool SameLuaScalar(lua_State* L, int first, int second)
{
	return lua_rawequal(L, first, second) ||
		(lua_type(L, first) == LUA_TNUMBER && lua_type(L, second) == LUA_TNUMBER &&
			std::isnan(lua_tonumber(L, first)) && std::isnan(lua_tonumber(L, second)));
}

static int WriteNamedScalar(lua_State* L, void* opaque)
{
	auto& request = *static_cast<NamedScalarWrite*>(opaque);
	auto* model = request.model;
	luaL_checkstack(L, 4, "writing a named data variable");
	lua_rawgeti(L, LUA_REGISTRYINDEX, model->valuestore_ref);
	if (!lua_istable(L, -1))
		return 0;
	lua_rawgeti(L, -1, request.ref);
	if (!IsWritableLuaScalar(lua_type(L, -1)))
		return 0;

	// This can allocate when pushing a string. Protect the Lua call and confirm
	// the leaf was unchanged if allocation ran a Lua finalizer.
	PushVariant(L, request.value);
	if (!model->context || lua_gethook(L) || !lua_istable(L, -3))
		return 0;
	lua_rawgeti(L, -3, request.ref);
	if (!SameLuaScalar(L, -1, -3))
		return 0;
	lua_pop(L, 1);
	lua_rawseti(L, -3, request.ref);
	request.written = true;
	return 0;
}

static bool RunNamedModelOperation(lua_State* L, LuaDataModel* model, int (*run)(lua_State*, void*), void* request)
{
	NamedModelOperation operation{L, run, request};
	const NativeModelAccess access(*model);
	const auto* context = model->context;
	int status;
	{
		// This is an internal storage operation. A debug return hook could
		// otherwise raise an error after the raw slot had already changed.
		const struct LuaOperationScope {
			lua_State* state;
			int top;
			lua_Hook hook;
			int mask;
			int count;
			NamedModelOperation* pending;
			~LuaOperationScope()
			{
				lua_settop(state, top);
				pending_named_operation = pending;
				if (hook || lua_gethook(state))
					lua_sethook(state, hook, mask, count);
			}
		} restore{L, lua_gettop(L), lua_gethook(L), lua_gethookmask(L), lua_gethookcount(L), pending_named_operation};
		if (restore.hook)
			lua_sethook(L, nullptr, 0, 0);
		pending_named_operation = &operation;
#if LUA_VERSION_NUM == 501
		status = lua_cpcall(L, InvokeNamedModelOperation, nullptr);
#else
		if (!lua_checkstack(L, 1))
			return false;
		lua_pushcfunction(L, InvokeNamedModelOperation);
		status = lua_pcall(L, 0, 0, 0);
#endif
	}
	// The bridge must only dirty its saved handle while the original model and
	// interpreter are still live. The access scope keeps the descriptor pinned.
	if (status != LUA_OK || model->context != context || Interpreter::GetLuaState() != L)
		return false;
	for (const auto* tracked = tracked_models; tracked; tracked = tracked->next)
		if (tracked == model)
			return true;
	return false;
}

static bool CanWriteNamedScalar(const Variant& value)
{
	switch (value.GetType())
	{
	case Variant::BOOL:
	case Variant::INT:
	case Variant::STRING: return true;
	case Variant::FLOAT:
	case Variant::DOUBLE: return std::isfinite(value.Get<double>());
	default: return false;
	}
}

static bool SetNamedScalar(lua_State* L, LuaDataModel* model, int ref, const Variant& value)
{
	if (!CanWriteNamedScalar(value))
		return false;
	NamedScalarWrite request{model, &value, ref};
	return RunNamedModelOperation(L, model, WriteNamedScalar, &request) && request.written;
}

bool LuaObjectDef::SetNamed(DataVariable& variable, const Variant& value)
{
	named_write = true;
	return variable.Set(value);
}

static bool SetNamedPathScalar(lua_State* L, LuaDataModel* model, int ref, NamedPathWrite& request, const Variant& value);

bool LuaObjectDef::Set(void* ptr, const Variant& variant)
]=] bindings "${bindings}")

    string(REPLACE [=[	if (!L || !model->context || ref == LUA_REFNIL)
		return false;
	PushVariant(L, &variant);]=] [=[	// Consume the request before any Lua operation can trigger a finalizer.
	const bool checked_write = named_write;
	named_write = false;
	auto* path_write = named_path_write;
	named_path_write = nullptr;
	if (!L || !model->context || ref == LUA_REFNIL)
		return false;
	if (path_write)
		return SetNamedPathScalar(L, model, ref, *path_write, variant);
	if (checked_write)
		return SetNamedScalar(L, model, ref, variant);
	PushVariant(L, &variant);]=] bindings "${bindings}")

    string(REPLACE [=[} // namespace Lua
} // namespace Rml
]=] [=[static LuaDataModel* GetLuaVariableOwner(const DataVariable& variable)
{
	const auto* definition = Detail::DataVariableAccessor::GetDefinition(variable);
	for (auto* model = tracked_models; model; model = model->next)
		if (model->objectDef == definition)
			return model;
	return nullptr;
}

static bool IsLiveLuaVariableOwner(const LuaDataModel& model, const Context& context)
{
	const auto* state = Interpreter::GetLuaState();
	return state && model.context == &context && model.native_state == state;
}

static sharp::DataVariableWriteResult WriteLuaDataVariable(Context& context, DataVariable& variable, const Variant* value)
{
	using Result = sharp::DataVariableWriteResult;
	auto* model = GetLuaVariableOwner(variable);
	if (!model)
		return Result::Unrecognized;
	if (!IsLiveLuaVariableOwner(*model, context))
		return Result::Rejected;
	if (!value)
		return Result::InvalidText;
	return model->objectDef->SetNamed(variable, *value) ? Result::Written : Result::Rejected;
}

} // namespace Lua
} // namespace Rml

#include "lua_data_model_inspection.hpp"
#include "lua_data_model_path_write.hpp"

sharp::DataVariableWriteResult sharp_lua::write_data_variable(Rml::Context& context, Rml::DataVariable& variable, const Rml::Variant* value) noexcept
{
	try { return Rml::Lua::WriteLuaDataVariable(context, variable, value); }
	catch (...) { return sharp::DataVariableWriteResult::Rejected; }
}
]=] bindings "${bindings}")

    sharp_write_guarded_rmlui_source("${output}" "${bindings}"
        "d3a15719ae48a90f1f2a2c2b310d80d6e98764640c5fa223649453110514d461")
endfunction()
