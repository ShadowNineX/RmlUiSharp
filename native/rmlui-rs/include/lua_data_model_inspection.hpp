#pragma once

#include <cstring>

// Included by the guarded LuaDataModel.cpp after it defines the private model and proxy types.
namespace Rml::Lua {

struct NamedScalarInspection {
	const Variant* path;
	size_t count;
	sharp::DataVariableInspection operation;
	LuaDataModel* model = nullptr;
	int root_ref = LUA_REFNIL;
	Variant* result = nullptr;
	bool inspected = false;
	const void* original_values = nullptr;
	int staged_ref = LUA_REFNIL;
};

struct LuaTablePath {
	int first_key;
	int metatable_key;
	int proxy_metatable;
	int values;
	int tables;
};

static size_t RawLuaLength(lua_State* L, int index)
{
#if LUA_VERSION_NUM < 502
	return lua_objlen(L, index);
#else
	return lua_rawlen(L, index);
#endif
}

static const TableProxy* InspectTableProxy(lua_State* L, int index, int proxy_metatable, const LuaDataModel& model)
{
	if (lua_type(L, index) != LUA_TUSERDATA || RawLuaLength(L, index) != sizeof(TableProxy) ||
		!lua_getmetatable(L, index))
		return nullptr;
	const bool matches = lua_rawequal(L, -1, proxy_metatable);
	lua_pop(L, 1);
	if (!matches)
		return nullptr;
	const auto* proxy = static_cast<const TableProxy*>(lua_touserdata(L, index));
	return proxy && proxy->model == &model && proxy->table_ref > 0 && proxy->table_ref < model.next_value_ref ? proxy : nullptr;
}

static bool ReadCachedChildRef(lua_State* L, int tables, int key, const TableProxy& proxy,
	const LuaDataModel& model, int& result)
{
	lua_rawgeti(L, tables, proxy.table_ref);
	if (!lua_istable(L, -1))
	{
		lua_pop(L, 1);
		return false;
	}
	lua_pushvalue(L, key);
	lua_rawget(L, -2);
	const int type = lua_type(L, -1);
	const auto ref = type == LUA_TNUMBER ? lua_tonumber(L, -1) : 0;
	lua_pop(L, 2);
	if (type == LUA_TNIL)
	{
		result = LUA_REFNIL;
		return true;
	}
	if (!(ref >= 1 && ref < model.next_value_ref) || ref != static_cast<int>(ref))
		return false;
	result = static_cast<int>(ref);
	return true;
}

static bool InspectTableChild(lua_State* L, int current, int key, const LuaTablePath& path, const LuaDataModel& model)
{
	if (const auto* proxy = InspectTableProxy(L, current, path.proxy_metatable, model))
	{
		int ref;
		if (!ReadCachedChildRef(L, path.tables, key, *proxy, model, ref))
			return false;
		if (ref != LUA_REFNIL)
		{
			// A mapped slot shadows its backing key even when its current value is nil.
			lua_rawgeti(L, path.values, ref);
			lua_replace(L, current);
			return true;
		}
		lua_rawgeti(L, path.values, proxy->table_ref);
	}
	else
		lua_pushvalue(L, current);

	if (!lua_istable(L, -1))
		return false;
	lua_pushvalue(L, key);
	lua_rawget(L, -2);
	lua_replace(L, current);
	lua_settop(L, current);
	return true;
}

static bool PrepareLuaTablePath(lua_State* L, const LuaDataModel& model, int root_ref,
	const Variant* keys, size_t count, size_t retained, LuaTablePath& path)
{
	constexpr int additional_slots = 12;
	constexpr auto maximum = static_cast<size_t>(std::numeric_limits<int>::max() - additional_slots);
	if (count > maximum || retained > maximum - count)
		return false;
	luaL_checkstack(L, static_cast<int>(count + retained) + additional_slots, "resolving a Lua data variable path");
	path.first_key = lua_gettop(L) + 1;
	// Intern all keys before reading the live root. No allocations or callbacks are needed during traversal.
	for (size_t i = 0; i < count; ++i)
	{
		const auto& key = keys[i];
		if (key.GetType() == Variant::INT)
		{
			const int index = key.GetReference<int>();
			if (index < 0 || static_cast<uint64_t>(index) >= static_cast<uint64_t>(std::numeric_limits<lua_Integer>::max()))
				return false;
			lua_pushinteger(L, static_cast<lua_Integer>(index) + 1);
		}
		else if (key.GetType() == Variant::STRING)
		{
			const auto& name = key.GetReference<String>();
			lua_pushlstring(L, name.data(), name.size());
		}
		else
			return false;
	}
	lua_pushliteral(L, RMLTABLEPROXY);
	if (!model.context || lua_gethook(L) || root_ref <= 0 || root_ref >= model.next_value_ref)
		return false;
	path.metatable_key = lua_gettop(L);
	lua_pushvalue(L, path.metatable_key);
	lua_rawget(L, LUA_REGISTRYINDEX);
	path.proxy_metatable = lua_gettop(L);
	lua_rawgeti(L, LUA_REGISTRYINDEX, model.valuestore_ref);
	path.values = lua_gettop(L);
	lua_rawgeti(L, LUA_REGISTRYINDEX, model.tablestore_ref);
	path.tables = lua_gettop(L);
	return lua_istable(L, path.proxy_metatable) && lua_istable(L, path.values) && lua_istable(L, path.tables);
}

static bool PushWritableLuaChild(lua_State* L, int parent, int key, const LuaTablePath& path,
	const LuaDataModel& model, int root_ref, int& ref)
{
	const auto* proxy = InspectTableProxy(L, parent, path.proxy_metatable, model);
	// A proxy saved into a different root's backing table still belongs to the original root.
	if (!proxy || proxy->key_ref != root_ref ||
		!ReadCachedChildRef(L, path.tables, key, *proxy, model, ref) || ref == LUA_REFNIL)
		return false;
	lua_rawgeti(L, path.values, ref);
	return true;
}

static bool IsLiveLuaPathStorage(lua_State* L, const LuaTablePath& path, const LuaDataModel& model)
{
	if (!model.context || lua_gethook(L) || Interpreter::GetLuaState() != L)
		return false;
	lua_pushvalue(L, path.metatable_key);
	lua_rawget(L, LUA_REGISTRYINDEX);
	lua_rawgeti(L, LUA_REGISTRYINDEX, model.valuestore_ref);
	lua_rawgeti(L, LUA_REGISTRYINDEX, model.tablestore_ref);
	const bool unchanged = lua_rawequal(L, -3, path.proxy_metatable) &&
		lua_rawequal(L, -2, path.values) && lua_rawequal(L, -1, path.tables);
	lua_pop(L, 3);
	return unchanged;
}

static int MaterializeLuaVariable(lua_State* L, void* opaque)
{
	auto& request = *static_cast<NamedScalarInspection*>(opaque);
	auto& model = *request.model;
	LuaTablePath path;
	if (request.count == 0 || !PrepareLuaTablePath(L, model, request.root_ref, request.path, request.count, request.count, path) ||
		lua_topointer(L, path.values) != request.original_values || !IsLiveLuaPathStorage(L, path, model))
		return 0;

	lua_rawgeti(L, path.values, request.root_ref);
	const int first = lua_gettop(L);
	const int parent = first + static_cast<int>(request.count) - 1;
	int ref = LUA_REFNIL;
	for (int index = first; index < parent; ++index)
		if (!PushWritableLuaChild(L, index, path.first_key + index - first, path, model, request.root_ref, ref))
			return 0;

	const int key = path.first_key + static_cast<int>(request.count) - 1;
	const auto* proxy = InspectTableProxy(L, parent, path.proxy_metatable, model);
	if (!proxy || proxy->key_ref != request.root_ref ||
		!ReadCachedChildRef(L, path.tables, key, *proxy, model, ref))
		return 0;

	if (ref != LUA_REFNIL)
	{
		lua_rawgeti(L, path.values, ref);
		request.inspected = IsWritableLuaScalar(lua_type(L, -1));
		return 0;
	}

	lua_rawgeti(L, path.tables, proxy->table_ref);
	const int child_map = lua_gettop(L);
	lua_rawgeti(L, path.values, proxy->table_ref);
	const int backing = lua_gettop(L);
	if (!lua_istable(L, backing))
		return 0;

	lua_pushvalue(L, key);
	lua_rawget(L, backing);
	const int scalar = lua_gettop(L);
	if (!IsWritableLuaScalar(lua_type(L, scalar)) || model.next_value_ref == std::numeric_limits<int>::max())
		return 0;

	// Keep the Lua scalar as-is, including the integer subtype and the entire string.
	// A raw insert can grow a table, but it does not dispatch hooks or finalizers.
	lua_pushvalue(L, scalar);
	request.staged_ref = StoreValueReference(L, &model, path.values);

	// Publish only to the same live ancestry and still-empty cache entry.
	if (!IsLiveLuaPathStorage(L, path, model))
		return 0;
	lua_rawgeti(L, path.values, request.root_ref);
	const int current = lua_gettop(L);
	for (int index = first; index < parent; ++index)
	{
		if (!lua_rawequal(L, current, index) ||
			!PushWritableLuaChild(L, current, path.first_key + index - first, path, model, request.root_ref, ref))
			return 0;
		lua_replace(L, current);
	}
	if (!lua_rawequal(L, current, parent) || proxy->key_ref != request.root_ref ||
		!ReadCachedChildRef(L, path.tables, key, *proxy, model, ref) || ref != LUA_REFNIL)
		return 0;
	lua_rawgeti(L, path.tables, proxy->table_ref);
	lua_rawgeti(L, path.values, proxy->table_ref);
	if (!lua_rawequal(L, -2, child_map) || !lua_rawequal(L, -1, backing))
		return 0;
	lua_pushvalue(L, key);
	lua_rawget(L, backing);
	if (!SameLuaScalar(L, -1, scalar))
		return 0;
#if LUA_VERSION_NUM >= 503
	if (lua_isinteger(L, -1) != lua_isinteger(L, scalar))
		return 0;
#endif
	// Keep the original path and release the comparison values before publishing.
	lua_settop(L, scalar);
	lua_pushvalue(L, key);
	lua_pushinteger(L, request.staged_ref);
	lua_rawset(L, child_map);
	request.inspected = true;
	return 0;
}

static bool MaterializeNamedScalar(lua_State* L, LuaDataModel* model, NamedScalarInspection& request)
{
	lua_Debug frame;
	// An active proxy lookup may still publish its own cache entry after a callback.
	if (model->native_access_depth != 0 || lua_getstack(L, 0, &frame) ||
		!lua_checkstack(L, 2))
		return false;

	// Pin the actual value store in the outer frame. A failed publishing insert
	// can then clear the already-existing staged slot without allocating.
	lua_rawgeti(L, LUA_REGISTRYINDEX, model->valuestore_ref);
	if (!lua_istable(L, -1))
	{
		lua_pop(L, 1);
		return false;
	}
	request.original_values = lua_topointer(L, -1);
	const bool completed = RunNamedModelOperation(L, model, MaterializeLuaVariable, &request) && request.inspected;
	if (!completed && request.staged_ref != LUA_REFNIL && !request.inspected)
	{
		lua_pushnil(L);
		lua_rawseti(L, -2, request.staged_ref);
	}
	lua_pop(L, 1);
	return completed;
}

static int InspectLuaVariable(lua_State* L, void* opaque)
{
	auto& request = *static_cast<NamedScalarInspection*>(opaque);
	auto& model = *request.model;
	LuaTablePath path;
	if (!PrepareLuaTablePath(L, model, request.root_ref, request.path, request.count, 0, path))
		return 0;
	lua_rawgeti(L, path.values, request.root_ref);
	const int current = lua_gettop(L);
	if (!InspectTableProxy(L, current, path.proxy_metatable, model))
		return 0;
	for (size_t i = 0; i < request.count; ++i)
		if (!InspectTableChild(L, current, path.first_key + static_cast<int>(i), path, model))
			return 0;

	auto& result = *request.result;
	if (request.operation == sharp::DataVariableInspection::RawSequenceLength)
	{
		const auto* proxy = InspectTableProxy(L, current, path.proxy_metatable, model);
		if (!proxy)
			return 0;
		lua_rawgeti(L, path.values, proxy->table_ref);
		if (!lua_istable(L, -1))
			return 0;
		const auto length = RawLuaLength(L, -1);
		if (length > static_cast<size_t>(std::numeric_limits<int>::max()))
			return 0;
		result = static_cast<int>(length);
	}
	else switch (lua_type(L, current))
	{
	case LUA_TBOOLEAN: result = lua_toboolean(L, current) != 0; break;
	case LUA_TNUMBER: result = static_cast<double>(lua_tonumber(L, current)); break;
	case LUA_TSTRING:
	{
		size_t length = 0;
		const auto* text = lua_tolstring(L, current, &length);
		// The managed native-variant wire uses null-terminated strings.
		if (!text || std::memchr(text, '\0', length))
			return 0;
		try { result = String(text, length); }
		catch (...) { return 0; }
		break;
	}
	default: return 0;
	}
	request.inspected = true;
	return 0;
}

static bool InspectNamedScalar(lua_State* L, LuaDataModel* model, int ref, NamedScalarInspection& request, Variant& value)
{
	request.model = model;
	request.root_ref = ref;
	if (request.operation == sharp::DataVariableInspection::MaterializeScalarLeaf)
		return MaterializeNamedScalar(L, model, request);
	request.result = &value;
	return RunNamedModelOperation(L, model, InspectLuaVariable, &request) && request.inspected;
}

bool LuaObjectDef::InspectNamed(DataVariable& variable, NamedScalarInspection& request, Variant& value)
{
	// Use the original reference carried by the resolved native DataVariable.
	named_inspection = &request;
	return variable.Get(value);
}

} // namespace Rml::Lua

sharp::DataVariableInspectionResult sharp_lua::inspect_data_variable(Rml::Context& context, Rml::DataVariable& variable,
	const Rml::Variant* path, size_t size, sharp::DataVariableInspection operation, Rml::Variant& value) noexcept
{
	using Result = sharp::DataVariableInspectionResult;
	auto* model = Rml::Lua::GetLuaVariableOwner(variable);
	if (!model)
		return Result::Unrecognized;
	if (!Rml::Lua::IsLiveLuaVariableOwner(*model, context))
		return Result::Rejected;
	Rml::Lua::NamedScalarInspection request{path, size, operation};
	try { return model->objectDef->InspectNamed(variable, request, value) ? Result::Inspected : Result::Rejected; }
	catch (...) { return Result::Rejected; }
}

sharp::DataVariableInspectionResult sharp_lua::materialize_data_variable_path(Rml::Context& context, Rml::DataVariable& variable,
	const Rml::Variant* path, size_t size) noexcept
{
	try
	{
		Rml::Variant unused;
		return inspect_data_variable(context, variable, path, size, sharp::DataVariableInspection::MaterializeScalarLeaf, unused);
	}
	catch (...)
	{
		return sharp::DataVariableInspectionResult::Rejected;
	}
}
