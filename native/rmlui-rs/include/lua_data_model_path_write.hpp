#pragma once

// Included by the guarded LuaDataModel.cpp after its Lua table inspection helpers.
namespace Rml::Lua {

struct NamedPathWrite {
	const Variant* keys;
	size_t count;
	LuaDataModel* model = nullptr;
	int root_ref = LUA_REFNIL;
	const Variant* value = nullptr;
	bool written = false;
};

static bool PushWritableLuaChild(lua_State* L, int parent, int key, const LuaTablePath& path,
	const NamedPathWrite& request, int& ref)
{
	const auto* proxy = InspectTableProxy(L, parent, path.proxy_metatable, *request.model);
	// A proxy saved into a different root's backing table still belongs to the original root.
	if (!proxy || proxy->key_ref != request.root_ref ||
		!ReadCachedChildRef(L, path.tables, key, *proxy, *request.model, ref) || ref == LUA_REFNIL)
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

static int WriteNamedPath(lua_State* L, void* opaque)
{
	auto& request = *static_cast<NamedPathWrite*>(opaque);
	const auto& model = *request.model;
	LuaTablePath path;
	if (!PrepareLuaTablePath(L, model, request.root_ref, request.keys, request.count, request.count, path))
		return 0;

	// Keep every proxy and the current scalar on the stack through conversion so
	// a finalizer cannot release an ancestor and then reuse its identity.
	lua_rawgeti(L, path.values, request.root_ref);
	const int first = lua_gettop(L);
	int leaf_ref = LUA_REFNIL;
	for (int i = 0; i < static_cast<int>(request.count); ++i)
		if (!PushWritableLuaChild(L, first + i, path.first_key + i, path, request, leaf_ref))
			return 0;
	const int original = lua_gettop(L);
	if (!IsWritableLuaScalar(lua_type(L, original)))
		return 0;

	PushVariant(L, request.value);
	if (!IsLiveLuaPathStorage(L, path, model))
		return 0;

	// A conversion can allocate a Lua string and run finalizers. Walk again from
	// the original root and require the same path objects, leaf slot and value.
	lua_rawgeti(L, path.values, request.root_ref);
	const int current = lua_gettop(L);
	int current_ref = LUA_REFNIL;
	for (int i = 0; i < static_cast<int>(request.count); ++i)
	{
		if (!lua_rawequal(L, current, first + i) ||
			!PushWritableLuaChild(L, current, path.first_key + i, path, request, current_ref))
			return 0;
		lua_replace(L, current);
	}
	if (current_ref != leaf_ref || !SameLuaScalar(L, current, original))
		return 0;
#if LUA_VERSION_NUM >= 503
	if (lua_isinteger(L, current) != lua_isinteger(L, original))
		return 0;
#endif
	lua_pop(L, 1);
	// The scalar slot already exists. This assignment needs neither a new
	// registry reference nor a write into the shared backing Lua table.
	lua_rawseti(L, path.values, leaf_ref);
	request.written = true;
	return 0;
}

static bool SetNamedPathScalar(lua_State* L, LuaDataModel* model, int ref, NamedPathWrite& request, const Variant& value)
{
	if (!CanWriteNamedScalar(value))
		return false;
	request.model = model;
	request.root_ref = ref;
	request.value = &value;
	return RunNamedModelOperation(L, model, WriteNamedPath, &request) && request.written;
}

bool LuaObjectDef::SetNamedPath(DataVariable& variable, NamedPathWrite& request, const Variant& value)
{
	// Let DataVariable pass its actual Lua root ref to Set.
	named_path_write = &request;
	return variable.Set(value);
}

} // namespace Rml::Lua

sharp::DataVariableWriteResult sharp_lua::write_data_variable_path(Rml::Context& context, Rml::DataVariable& variable,
	const Rml::Variant* path, size_t size, const Rml::Variant* value) noexcept
{
	using Result = sharp::DataVariableWriteResult;
	auto* model = Rml::Lua::GetLuaVariableOwner(variable);
	if (!model)
		return Result::Unrecognized;
	if (!Rml::Lua::IsLiveLuaVariableOwner(*model, context) || !path || size == 0)
		return Result::Rejected;
	if (!value)
		return Result::InvalidText;
	Rml::Lua::NamedPathWrite request{path, size};
	try { return model->objectDef->SetNamedPath(variable, request, *value) ? Result::Written : Result::Rejected; }
	catch (...) { return Result::Rejected; }
}
