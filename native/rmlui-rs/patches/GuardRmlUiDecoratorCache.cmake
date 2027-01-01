set(sharp_decorator_cache_files
    Include/RmlUi/Core/Decorator.h
    Include/RmlUi/Core/StyleSheet.h
    Source/Core/StyleSheet.cpp)

function(sharp_stage_rmlui_decorator_cache original staged)
    foreach(file IN LISTS sharp_decorator_cache_files)
        set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${original}/${file}")
    endforeach()

    set(manager_header Include/RmlUi/Core/RenderManager.h)
    # Compose with the already-guarded texture source generation patch.
    sharp_read_pinned_rmlui_source("${staged}/${manager_header}"
        "a8bef0f78748d89ce0cf9933da5c7ecf066f1ff439b64873bf0bdd768c209757" manager)
    string(REPLACE [[	const std::uint64_t texture_cache_generation;]] [=[	const std::uint64_t texture_cache_generation;
	std::shared_ptr<const bool> decorator_cache_lifetime;]=] manager "${manager}")
    string(REPLACE [[	friend class TextureSource;]] [=[	friend class TextureSource;
	friend class StyleSheet;]=] manager "${manager}")
    sharp_write_guarded_rmlui_source("${staged}/${manager_header}" "${manager}" "e89f018c5b33946b1828a3520dd9762232297c098479f475af0b4bb105e7bc89")

    set(decorator_header Include/RmlUi/Core/Decorator.h)
    sharp_read_pinned_rmlui_source("${original}/${decorator_header}"
        "45a36ab072f3a279561d7255f4eb2789cb9e2252a0de7ef76bd92bc4f9a3308b" decorator)
    string(REPLACE [[	// Stores a list of textures in use by this decorator.]] [=[	friend class StyleSheet;

	// Stores a list of textures in use by this decorator.]=] decorator "${decorator}")
    sharp_write_guarded_rmlui_source("${staged}/${decorator_header}" "${decorator}" "06d40e82f2c77b9b95909f629817628356da95626afd27bff2a68116186c7bba")

    set(sheet_header Include/RmlUi/Core/StyleSheet.h)
    sharp_read_pinned_rmlui_source("${original}/${sheet_header}"
        "b2d47e9bc256d63a78ded5dd5ee67294f092de517efc6050302bbbb1282f87bd" header)
    string(REPLACE [=[	// Cached decorator instances.
	using DecoratorCache = UnorderedMap<String, Vector<SharedPtr<const Decorator>>>;
	mutable DecoratorCache decorator_cache;]=] [=[	struct RendererDecoratorCache {
		std::weak_ptr<const bool> lifetime;
		DecoratorPtrList decorators;
	};
	struct DecoratorCacheEntry {
		DecoratorPtrList shared_decorators;
		UniquePtr<UnorderedMap<RenderManager*, RendererDecoratorCache>> renderer_decorators;
	};
	mutable UnorderedMap<String, DecoratorCacheEntry> decorator_cache;]=] header "${header}")
    # Allow the inspector to copy parsed media blocks into independent stylesheet views.
    string(REPLACE [[	friend Rml::StyleSheetContainer;]] [=[	friend Rml::StyleSheetContainer;
	friend class SharpMediaQueryInspector;]=] header "${header}")
    sharp_write_guarded_rmlui_source("${staged}/${sheet_header}" "${header}" "bf133c621bf86148d3563f3344bdf799936c23d5358301aab4a994e93fc55f54")

    set(sheet_source Source/Core/StyleSheet.cpp)
    sharp_read_pinned_rmlui_source("${original}/${sheet_source}"
        "b48237b384f213bff8c1160212d1b1e36626a40910b4c8c9d233d28dce6e052f" sheet)
    string(REPLACE [[#include "../../Include/RmlUi/Core/Profiling.h"]] [=[#include "../../Include/RmlUi/Core/Profiling.h"
#include "../../Include/RmlUi/Core/RenderManager.h"]=] sheet "${sheet}")
    string(REPLACE [=[	String key;]=] [=[	String key;
	DecoratorCacheEntry* cached = nullptr;]=] sheet "${sheet}")
    string(REPLACE [=[		auto it_cache = decorator_cache.find(key);
		if (it_cache != decorator_cache.end())
			return it_cache->second;]=] [=[		auto it_cache = decorator_cache.find(key);
		if (it_cache != decorator_cache.end())
		{
			cached = &it_cache->second;
			if (!cached->renderer_decorators)
				return cached->shared_decorators;

			// A sheet can outlive a manager, including reuse of its address.
			auto& renderer_decorators = *cached->renderer_decorators;
			for (auto it = renderer_decorators.begin(); it != renderer_decorators.end();)
			{
				if (it->second.lifetime.expired())
					it = renderer_decorators.erase(it);
				else
					++it;
			}
			auto it_renderer = renderer_decorators.find(&render_manager);
			if (it_renderer != renderer_decorators.end())
				return it_renderer->second.decorators;
		}]=] sheet "${sheet}")
    string(REPLACE [=[	DecoratorPtrList& decorators = enable_cache ? decorator_cache[key] : non_cached_decorator_list;
	decorators.reserve(declaration_list.list.size());]=] [=[	DecoratorPtrList cached_decorators;
	DecoratorPtrList& decorators = enable_cache ? cached_decorators : non_cached_decorator_list;
	decorators.reserve(declaration_list.list.size());]=] sheet "${sheet}")
    string(REPLACE [=[		SharedPtr<Decorator> decorator;]=] [=[		const auto index = decorators.size();
		if (cached && index < cached->shared_decorators.size() && cached->shared_decorators[index])
		{
			decorators.push_back(cached->shared_decorators[index]);
			continue;
		}

		SharedPtr<Decorator> decorator;]=] sheet "${sheet}")
    string(REPLACE [=[	return decorators;
}

const Sprite* StyleSheet::GetSprite]=] [=[	if (!enable_cache)
		return decorators;

	if (!cached)
	{
		cached = &decorator_cache[key];
		const bool renderer_bound = std::any_of(decorators.begin(), decorators.end(),
			[](const auto& decorator) { return decorator->GetNumTextures() > 0; });
		if (!renderer_bound)
			return cached->shared_decorators = std::move(decorators);

		// Keep texture-free instances shared, even in a mixed declaration list.
		cached->shared_decorators.resize(decorators.size());
		for (size_t i = 0; i < decorators.size(); ++i)
			if (decorators[i]->GetNumTextures() == 0)
				cached->shared_decorators[i] = decorators[i];
		cached->renderer_decorators = MakeUnique<UnorderedMap<RenderManager*, RendererDecoratorCache>>();
	}

	if (!render_manager.decorator_cache_lifetime)
		render_manager.decorator_cache_lifetime = std::make_shared<const bool>(true);
	auto& renderer_cache = (*cached->renderer_decorators)[&render_manager];
	renderer_cache.lifetime = render_manager.decorator_cache_lifetime;
	return renderer_cache.decorators = std::move(decorators);
}

const Sprite* StyleSheet::GetSprite]=] sheet "${sheet}")
    sharp_write_guarded_rmlui_source("${staged}/${sheet_source}" "${sheet}" "759830c72ed2a581e0d0f54baf1cea99380fd8180f8e2b4a6869d3351431e358")
endfunction()
