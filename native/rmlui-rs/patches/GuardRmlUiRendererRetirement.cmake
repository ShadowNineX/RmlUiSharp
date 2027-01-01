set(sharp_rmlui_renderer_retirement_files
    Include/RmlUi/Core/CallbackTexture.h
    Source/Core/RenderManagerAccess.h
    Source/Core/FontEngineDefault/FontProvider.h
    Source/Core/FontEngineDefault/FontFamily.h
    Source/Core/FontEngineDefault/FontFace.h
    Source/Core/FontEngineDefault/FontFaceHandleDefault.h
    Source/Core/FontEngineDefault/FontFaceLayer.h
    Source/Core/FontEngineDefault/FontProvider.cpp)

function(sharp_stage_rmlui_atlas_friend original staged file field input_checksum output_checksum)
    sharp_read_pinned_rmlui_source("${original}/${file}" "${input_checksum}" binding)
    string(REPLACE "	${field}" "	friend class SharpFontAtlasAccess;\n\n	${field}" binding "${binding}")
    sharp_write_guarded_rmlui_source("${staged}/${file}" "${binding}" "${output_checksum}")
endfunction()

function(sharp_stage_rmlui_renderer_retirement original staged)
    foreach(file IN LISTS sharp_rmlui_renderer_retirement_files)
        set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${original}/${file}")
    endforeach()

    sharp_stage_rmlui_atlas_friend("${original}" "${staged}" "Include/RmlUi/Core/CallbackTexture.h"
        "mutable SmallUnorderedMap<RenderManager*, CallbackTexture> textures;"
        "6841758a6ca51b767ba2068e5fd55154ddd2df2d3cc3f29504e4804306a6320a"
        "6369f65ce795fae0f897b283f1ee83f475e06c09b774c704e30a098a5165f023")
    sharp_stage_rmlui_atlas_friend("${original}" "${staged}" "Source/Core/FontEngineDefault/FontProvider.h"
        "FontFamilyMap font_families;"
        "9fe8bd5835535341df670ebfa3afc89cd05291b017aeefd1ba374da51b9feffa"
        "a09b043569f6cf18967d5d23a896ce9d31e14a5a13c1aed0a779397792480d07")
    sharp_stage_rmlui_atlas_friend("${original}" "${staged}" "Source/Core/FontEngineDefault/FontFamily.h"
        "FontFaceList font_faces;"
        "f46eea0d8a5038c553a953851264f829dae3037f4449d71aa683a2d21e030abf"
        "08da26941e5b854b230b3ac0cc1542d5c7249db5a136ac8323704bf63317ee34")
    sharp_stage_rmlui_atlas_friend("${original}" "${staged}" "Source/Core/FontEngineDefault/FontFace.h"
        "HandleMap handles;"
        "2e194c7c2f01128f80fd2a787281e77f9b39b6f544448a63e73e369ebdd06147"
        "fcb2dcd7e1a42020dbd9a22efbdaa02f308d4f99cf18dd256b26753941b321bf")
    sharp_stage_rmlui_atlas_friend("${original}" "${staged}" "Source/Core/FontEngineDefault/FontFaceHandleDefault.h"
        "FontLayerMap layers;"
        "38329aaa4fa80dfb734aa230cbf77594985da694ffafc5053db404ea3e1e672d"
        "ab267d43cd0186afb924a15697da628e878c680ccd1293f59a221e53b87afd1b")
    sharp_stage_rmlui_atlas_friend("${original}" "${staged}" "Source/Core/FontEngineDefault/FontFaceLayer.h"
        "TextureList textures_owned;"
        "7dfc1691f8f2fa224134b2fc75fcd0c7814363d11311559ea299361e1898ff76"
        "81595d42ee23795e948d898783118b14cbdcd6a0353e3f9691876b48d7873513")

    set(access_file "Source/Core/RenderManagerAccess.h")
    sharp_read_pinned_rmlui_source("${original}/${access_file}"
        "7594d9f5fbfdcd73dc9d64700720901f8be3cbc64a3e0d42d21427eb86c3ea2c" access)
    string(REPLACE "#include \"../../Include/RmlUi/Core/Types.h\""
        "#include \"../../Include/RmlUi/Core/Types.h\"\n#include \"TextureDatabase.h\"" access "${access}")
    string(REPLACE [=[class RenderManagerAccess {
private:]=] [=[class RenderManagerAccess {
public:
	static bool CanRetire(const RenderManager& manager, size_t font_atlas_count)
	{
		return manager.render_stack.empty() && manager.state.clip_mask_list.empty() && manager.geometry_list.size() == 0 &&
			manager.compiled_filter_count == 0 && manager.compiled_shader_count == 0 &&
			manager.texture_database->callback_database.size() == font_atlas_count;
	}

private:]=] access "${access}")
    sharp_write_guarded_rmlui_source("${staged}/${access_file}" "${access}"
        "e44b6f162e78d603edf89cb4430d659c2f50198aa852ab85feb6d4909d09f2db")

    set(provider_file "Source/Core/FontEngineDefault/FontProvider.cpp")
    sharp_read_pinned_rmlui_source("${original}/${provider_file}"
        "314e8be0e6f2012fe8ea6ee58cd9c0495d49df58f181ce1d55df2b23a08a03ab" provider)
    string(REPLACE "#include \"FontFamily.h\""
        "#include \"FontFamily.h\"\n#include \"FontFaceHandleDefault.h\"\n#include \"FontFaceLayer.h\"\n#include \"renderer_retirement.hpp\"" provider "${provider}")
    string(REPLACE [=[static FontProvider* g_font_provider = nullptr;]=] [=[static FontProvider* g_font_provider = nullptr;

std::size_t SharpFontAtlasAccess::VisitDefault(RenderManager& manager, bool release)
{
	std::size_t count = 0;
	if (g_font_provider)
		for (auto& family : g_font_provider->font_families)
			for (auto& face : family.second->font_faces)
				for (auto& handle : face.face->handles)
					for (auto& layer : handle.second->layers)
						// Cloned layers borrow another layer's textures, so visit only owners.
						for (auto& texture : layer.layer->textures_owned)
							count += VisitSource(texture, manager, release);
	return count;
}]=] provider "${provider}")
    sharp_write_guarded_rmlui_source("${staged}/${provider_file}" "${provider}"
        "78ce1002315f467ae23efb8b1e5def1c3bb96eefed6af0ab5d3c85265eba8ade")
endfunction()

function(sharp_guard_rmlui_renderer_retirement source_core output_core)
    if(SHARP_LUA)
        sharp_read_pinned_rmlui_source("${output_core}/Core.cpp"
            "d68c7f8aa2c42ed40a0ed0af94ec0463ad8b168173d7fd25262ae31d7ac4a681" core)
        set(output_checksum "71d4dda49fc4afceeaa56b3f3ce518fe03824c90c6f3e67b901f2aeedceaadd2")
    else()
        sharp_read_pinned_rmlui_source("${source_core}/Core.cpp"
            "3b9853e266fa7ed2fe6b510c70cce4d413f1340647f34e996790b99d73309a14" core)
        set(output_checksum "82970083083fffada61af47e723fd8968f1c007c7a952f7f9038bdd1c70d904f")
    endif()
    string(REPLACE "#include \"RenderManagerAccess.h\""
        "#include \"RenderManagerAccess.h\"\n#include \"renderer_retirement.hpp\"" core "${core}")
    string(REPLACE "if (num_contexts_using_manager == 0)"
        "if (num_contexts_using_manager == 0 && (!render_manager || RenderManagerAccess::CanRetire(*render_manager, 0)))" core "${core}")
    string(APPEND core [=[

bool sharp::retire_render_manager(Rml::RenderInterface* renderer, void* state, VisitRendererResources visit)
{
	using namespace Rml;
	if (!core_data || !renderer || renderer == GetRenderInterface())
		return false;
	auto& managers = core_data->render_managers;
	auto entry = managers.find(renderer);
	if (entry == managers.end())
		return true;
	if (auto* manager = entry->second.get())
	{
		for (const auto& context : core_data->contexts)
			if (&context.second->GetRenderManager() == manager)
				return false;
		auto font_count = visit(state, *manager, false);
#ifdef RMLUI_FONT_ENGINE_FREETYPE
		const bool default_fonts = font_interface && font_interface == core_data->default_font_interface.get();
		if (default_fonts)
			font_count += SharpFontAtlasAccess::VisitDefault(*manager, false);
#endif
		if (!RenderManagerAccess::CanRetire(*manager, font_count))
			return false;
		// Commit only after every live dependency has been ruled out.
#ifdef RMLUI_FONT_ENGINE_FREETYPE
		if (default_fonts)
			SharpFontAtlasAccess::VisitDefault(*manager, true);
#endif
		visit(state, *manager, true);
	}
	managers.erase(entry);
	return true;
}
]=])
    sharp_write_guarded_rmlui_source("${output_core}/Core.cpp" "${core}" "${output_checksum}")
endfunction()
