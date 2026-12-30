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

static bool InspectTableChild(lua_State* L, int current, int key, int values, int tables,
	int proxy_metatable, const LuaDataModel& model)
{
	if (const auto* proxy = InspectTableProxy(L, current, proxy_metatable, model))
	{
		lua_rawgeti(L, tables, proxy->table_ref);
		if (!lua_istable(L, -1))
			return false;
		lua_pushvalue(L, key);
		lua_rawget(L, -2);
		if (!lua_isnil(L, -1))
		{
			// A mapped slot shadows its backing key even when its current value is nil.
			if (lua_type(L, -1) != LUA_TNUMBER)
				return false;
			const auto ref = lua_tonumber(L, -1);
			if (!(ref >= 1 && ref < model.next_value_ref) || ref != static_cast<int>(ref))
				return false;
			lua_rawgeti(L, values, static_cast<int>(ref));
			lua_replace(L, current);
			lua_settop(L, current);
			return true;
		}
		lua_settop(L, current);
		lua_rawgeti(L, values, proxy->table_ref);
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

static int InspectLuaVariable(lua_State* L, void* opaque)
{
	auto& request = *static_cast<NamedScalarInspection*>(opaque);
	auto& model = *request.model;
	constexpr int additional_slots = 8;
	if (request.count > static_cast<size_t>(std::numeric_limits<int>::max() - additional_slots))
		return 0;
	luaL_checkstack(L, static_cast<int>(request.count) + additional_slots, "inspecting a named data variable");
	const int first_key = lua_gettop(L) + 1;
	// Intern all keys before reading the live root. No allocations or callbacks are needed during traversal.
	for (size_t i = 0; i < request.count; ++i)
	{
		const auto& key = request.path[i];
		if (key.GetType() == Variant::INT)
		{
			const int index = key.GetReference<int>();
			if (index < 0 || static_cast<uint64_t>(index) >= static_cast<uint64_t>(std::numeric_limits<lua_Integer>::max()))
				return 0;
			lua_pushinteger(L, static_cast<lua_Integer>(index) + 1);
		}
		else if (key.GetType() == Variant::STRING)
		{
			const auto& name = key.GetReference<String>();
			lua_pushlstring(L, name.data(), name.size());
		}
		else
			return 0;
	}
	lua_pushliteral(L, RMLTABLEPROXY);
	if (!model.context || lua_gethook(L) || request.root_ref <= 0 || request.root_ref >= model.next_value_ref)
		return 0;
	lua_rawget(L, LUA_REGISTRYINDEX);
	const int proxy_metatable = lua_gettop(L);
	lua_rawgeti(L, LUA_REGISTRYINDEX, model.valuestore_ref);
	const int values = lua_gettop(L);
	lua_rawgeti(L, LUA_REGISTRYINDEX, model.tablestore_ref);
	const int tables = lua_gettop(L);
	if (!lua_istable(L, proxy_metatable) || !lua_istable(L, values) || !lua_istable(L, tables))
		return 0;
	lua_rawgeti(L, values, request.root_ref);
	const int current = lua_gettop(L);
	if (!InspectTableProxy(L, current, proxy_metatable, model))
		return 0;
	for (size_t i = 0; i < request.count; ++i)
		if (!InspectTableChild(L, current, first_key + static_cast<int>(i), values, tables, proxy_metatable, model))
			return 0;

	auto& result = *request.result;
	if (request.operation == sharp::DataVariableInspection::RawSequenceLength)
	{
		const auto* proxy = InspectTableProxy(L, current, proxy_metatable, model);
		if (!proxy)
			return 0;
		lua_rawgeti(L, values, proxy->table_ref);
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
