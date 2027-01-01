set(sharp_texture_source_files Include/RmlUi/Core/RenderManager.h Include/RmlUi/Core/Texture.h Source/Core/Texture.cpp)

function(sharp_stage_rmlui_texture_source original staged)
    foreach(file IN LISTS sharp_texture_source_files)
        set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${original}/${file}")
    endforeach()

    set(manager_header Include/RmlUi/Core/RenderManager.h)
    sharp_read_pinned_rmlui_source("${original}/${manager_header}"
        "14984ddbb509ee3657407290d9993361f2b1a08793e64c1945136c62bf087d06" manager)
    string(REPLACE "#include \"Types.h\"" "#include \"Types.h\"\n#include <cstdint>" manager "${manager}")
    string(REPLACE "\tRenderInterface* render_interface = nullptr;"
        "\tconst std::uint64_t texture_cache_generation;\n\tRenderInterface* render_interface = nullptr;" manager "${manager}")
    string(REPLACE "\tfriend class RenderManagerAccess;" "\tfriend class RenderManagerAccess;\n\tfriend class TextureSource;"
        manager "${manager}")
    sharp_write_guarded_rmlui_source("${staged}/${manager_header}" "${manager}"
        "a8bef0f78748d89ce0cf9933da5c7ecf066f1ff439b64873bf0bdd768c209757")

    set(texture_header Include/RmlUi/Core/Texture.h)
    sharp_read_pinned_rmlui_source("${original}/${texture_header}"
        "5289499e6880cc7cccea12f4751a7bc65a58971ab8762c332800e67a89036167" header)
    string(REPLACE "#include \"Types.h\"" "#include \"Types.h\"\n#include <cstdint>" header "${header}")
    string(REPLACE [=[	mutable SmallUnorderedMap<RenderManager*, Texture> textures;]=] [=[	struct CachedTexture {
		std::uint64_t generation = 0;
		Texture texture;
	};
	mutable SmallUnorderedMap<RenderManager*, CachedTexture> textures;]=] header "${header}")
    sharp_write_guarded_rmlui_source("${staged}/${texture_header}" "${header}"
        "df3b5a227fbcc37ab78f5fb3c05e5e920da253ca23e875159855329319489ce6")

    set(texture_source Source/Core/Texture.cpp)
    sharp_read_pinned_rmlui_source("${original}/${texture_source}"
        "bf0d032aff43dcdc02d52bb4cbcd0508d88eb5275e8352e52658e13472cd39ab" texture)
    string(REPLACE [=[	Texture& texture = textures[&render_manager];
	if (!texture)
		texture = render_manager.LoadTexture(source, document_path);
	return texture;]=] [=[	auto& entry = textures[&render_manager];
	const auto generation = render_manager.texture_cache_generation;
	// Spritesheets can outlive a manager and its texture database.
	if (entry.generation != generation || !entry.texture)
		entry = {generation, render_manager.LoadTexture(source, document_path)};
	return entry.texture;]=] texture "${texture}")
    sharp_write_guarded_rmlui_source("${staged}/${texture_source}" "${texture}"
        "0e57c9e2f2581a52204256e2b70a96c0adb2c53e573f8a04124f25cc1879c909")
endfunction()

function(sharp_guard_rmlui_texture_manager source)
    set(manager "${${source}}")
    string(REPLACE "#include \"TextureDatabase.h\"" "#include \"TextureDatabase.h\"\n#include <atomic>\n#include <exception>"
        manager "${manager}")
    string(REPLACE [=[RenderManager::RenderManager(RenderInterface* render_interface) : render_interface(render_interface), texture_database(MakeUnique<TextureDatabase>())]=] [=[namespace {
	std::uint64_t NextTextureCacheGeneration()
	{
		static std::atomic<std::uint64_t> next_generation{1};
		const auto generation = next_generation.fetch_add(1, std::memory_order_relaxed);
		if (generation == 0)
			std::terminate();
		return generation;
	}
}

RenderManager::RenderManager(RenderInterface* render_interface) :
	texture_cache_generation(NextTextureCacheGeneration()), render_interface(render_interface), texture_database(MakeUnique<TextureDatabase>())]=]
        manager "${manager}")
    set(${source} "${manager}" PARENT_SCOPE)
endfunction()
