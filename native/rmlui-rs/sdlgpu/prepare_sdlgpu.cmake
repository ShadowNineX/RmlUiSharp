# Extend only the pinned SDL backend's private command queue and render pass.
include("${CMAKE_CURRENT_LIST_DIR}/prepare_layers.cmake")
include("${CMAKE_CURRENT_LIST_DIR}/prepare_gradients.cmake")
include("${CMAKE_CURRENT_LIST_DIR}/shaders/embed_shaders.cmake")

function(rmlui_prepare_sdlgpu source_path output_path)
    set(header "${source_path}/RmlUi_Renderer_SDL_GPU.h")
    set(source "${source_path}/RmlUi_Renderer_SDL_GPU.cpp")
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${header}" "${source}")
    file(SHA256 "${header}" header_hash)
    file(SHA256 "${source}" source_hash)
    if(NOT header_hash STREQUAL "726419714fbed50c8211f9cbd5d1c570ce5b365b608cc25ddb3f5544b359ebc3" OR
       NOT source_hash STREQUAL "3e9bb95d30cdc95e0b431a629a7dd8288853d2842e3218874faab1f26ecbc66a")
        message(FATAL_ERROR "The RmlUi SDL GPU backend changed. Review the stencil and layer integration against the pinned source.")
    endif()
    file(READ "${header}" header_text)
    file(READ "${source}" source_text)

    string(REPLACE "RenderInterface_SDL_GPU(SDL_GPUDevice* device, SDL_Window* window);"
        "RenderInterface_SDL_GPU(SDL_GPUDevice* device, SDL_Window* window, SDL_GPUTextureFormat stencil_format = SDL_GPU_TEXTUREFORMAT_INVALID);"
        header_text "${header_text}")
    string(REPLACE "SDL_GPUGraphicsPipeline* texture_pipeline;" "SDL_GPUGraphicsPipeline* texture_pipeline = nullptr;" header_text "${header_text}")
    string(REPLACE "SDL_GPUGraphicsPipeline* color_pipeline;" "SDL_GPUGraphicsPipeline* color_pipeline = nullptr;" header_text "${header_text}")
    string(REPLACE "SDL_GPUSampler* linear_sampler;" "SDL_GPUSampler* linear_sampler = nullptr;" header_text "${header_text}")
    string(REPLACE "\nprivate:" [=[
	void EnableClipMask(bool enable) override;
	void RenderToClipMask(Rml::ClipMaskOperation operation, Rml::CompiledGeometryHandle geometry, Rml::Vector2f translation) override;

private:
	const SDL_GPUTextureFormat stencil_format;
	SDL_GPUTexture* stencil_texture = nullptr;
	SDL_GPUGraphicsPipeline* masked_color_pipeline = nullptr;
	SDL_GPUGraphicsPipeline* masked_texture_pipeline = nullptr;
	SDL_GPUGraphicsPipeline* replace_stencil_pipeline = nullptr;
	SDL_GPUGraphicsPipeline* intersect_stencil_pipeline = nullptr;
	uint32_t stencil_width = 0;
	uint32_t stencil_height = 0;
	bool clip_enabled = false;
	bool first_stencil_pass = true;
	bool clear_stencil = true;
	uint8_t clear_stencil_value = 0;
	int clip_reference = 0;
	bool stencil_pass_error = false;
	bool geometry_upload_error = false;
	void CreateStencilPipelines(SDL_GPUGraphicsPipelineCreateInfo info, SDL_GPUColorTargetDescription target, SDL_GPUShader* color, SDL_GPUShader* texture);
	void ReleaseStencilResources();
	void PrepareStencilFrame(uint32_t width, uint32_t height);
	SDL_GPUDepthStencilTargetInfo StencilTarget();
	bool DrawGeometry(Rml::CompiledGeometryHandle handle, Rml::Vector2f translation, Rml::TextureHandle texture,
	                  SDL_GPUGraphicsPipeline* pipeline, uint8_t stencil_reference, float opacity = 1.f);
	void DrawClipMask(Rml::ClipMaskOperation operation, Rml::CompiledGeometryHandle geometry, Rml::Vector2f translation);
]=] header_text "${header_text}")
    string(REPLACE "\n\tstruct EnableScissorRegionCommand : Command" [=[
	struct EnableClipMaskCommand : Command {
		explicit EnableClipMaskCommand(bool enable) : enable(enable) {}
		void Update(RenderInterface_SDL_GPU& renderer) override { renderer.clip_enabled = enable; }
		bool enable;
	};
	struct RenderClipMaskCommand : Command {
		RenderClipMaskCommand(Rml::ClipMaskOperation operation, Rml::CompiledGeometryHandle geometry, Rml::Vector2f translation) :
			operation(operation), geometry(geometry), translation(translation) {}
		void Update(RenderInterface_SDL_GPU& renderer) override { renderer.DrawClipMask(operation, geometry, translation); }
		Rml::ClipMaskOperation operation;
		Rml::CompiledGeometryHandle geometry;
		Rml::Vector2f translation;
	};

	struct EnableScissorRegionCommand : Command]=] header_text "${header_text}")

    string(REPLACE "#include <SDL3_image/SDL_image.h>" "#include <SDL3_image/SDL_image.h>\n#include <RmlUi/Core/Core.h>\n#include <stdexcept>" source_text "${source_text}")
    string(REPLACE "\tSDL_GPUShader* vert_shader = CreateShaderFromMemory(device, ShaderTypeVert);"
        "\tSDL_GPUShader* vert_shader = CreateShaderFromMemory(device, ShaderTypeVert);\n\tif (!color_shader || !texture_shader || !vert_shader)\n\t{\n\t\tif (color_shader) SDL_ReleaseGPUShader(device, color_shader);\n\t\tif (texture_shader) SDL_ReleaseGPUShader(device, texture_shader);\n\t\tif (vert_shader) SDL_ReleaseGPUShader(device, vert_shader);\n\t\treturn;\n\t}"
        source_text "${source_text}")
    string(REPLACE "\tinfo.target_info.color_target_descriptions = &target;"
        "\tinfo.target_info.color_target_descriptions = &target;\n\tinfo.target_info.has_depth_stencil_target = stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID;\n\tinfo.target_info.depth_stencil_format = stencil_format;"
        source_text "${source_text}")
    string(REPLACE "\tSDL_ReleaseGPUShader(device, color_shader);"
        "\tif (stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID)\n\t\tCreateStencilPipelines(info, target, color_shader, texture_shader);\n\tSDL_ReleaseGPUShader(device, color_shader);"
        source_text "${source_text}")
    string(REPLACE "RenderInterface_SDL_GPU(SDL_GPUDevice* device, SDL_Window* window) :\n\tdevice(device)"
        "RenderInterface_SDL_GPU(SDL_GPUDevice* device, SDL_Window* window, SDL_GPUTextureFormat stencil_format) :\n\tstencil_format(stencil_format), device(device)"
        source_text "${source_text}")
    string(REPLACE "\tCreatePipelines();"
        "\tCreatePipelines();\n\tif (!texture_pipeline || !color_pipeline)\n\t{\n\t\tShutdown();\n\t\tthrow std::runtime_error(\"Failed to create essential SDL GPU pipelines.\");\n\t}\n\tif (stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID &&\n\t\t(!masked_color_pipeline || !masked_texture_pipeline ||\n\t\t !replace_stencil_pipeline || !intersect_stencil_pipeline))\n\t{\n\t\tShutdown();\n\t\tthrow std::runtime_error(\"Failed to create SDL GPU clip mask pipelines.\");\n\t}"
        source_text "${source_text}")
    string(REPLACE "\tSDL_ReleaseGPUGraphicsPipeline(device, texture_pipeline);"
        "\tif (texture_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, texture_pipeline);\n\tReleaseStencilResources();"
        source_text "${source_text}")
    string(REPLACE "\tSDL_ReleaseGPUGraphicsPipeline(device, color_pipeline);" "\tif (color_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, color_pipeline);"
        source_text "${source_text}")
    string(REPLACE "\tSDL_ReleaseGPUSampler(device, linear_sampler);" "\tif (linear_sampler) SDL_ReleaseGPUSampler(device, linear_sampler);"
        source_text "${source_text}")
    string(REPLACE "\tthis->command_buffer = command_buffer;"
        "\tPrepareStencilFrame(width, height);\n\tgeometry_upload_error = false;\n\tthis->command_buffer = command_buffer;" source_text "${source_text}")
    string(REPLACE "\trender_pass = SDL_BeginGPURenderPass(command_buffer, &color_info, 1, nullptr);"
        "\tauto stencil = StencilTarget();\n\trender_pass = SDL_BeginGPURenderPass(command_buffer, &color_info, 1, stencil.texture ? &stencil : nullptr);\n\tif (render_pass)\n\t{\n\t\tfirst_stencil_pass = false;\n\t\tclear_stencil = false;\n\t}"
        source_text "${source_text}")
    string(REPLACE "\t\tLog::Message(Log::LT_ERROR, \"Failed to acquire command buffer: %s\", SDL_GetError());\n\t\treturn;"
        "\t\tLog::Message(Log::LT_ERROR, \"Failed to create SDL GPU sampler: %s\", SDL_GetError());\n\t\tShutdown();\n\t\tthrow std::runtime_error(\"Failed to create the SDL GPU sampler.\");"
        source_text "${source_text}")

    # RmlUi can skip a mask callback when its geometry upload failed.
    string(REPLACE "\tif (!BeginCopyPass())\n\t{\n\t\treturn 0;"
        "\tif (!BeginCopyPass())\n\t{\n\t\tgeometry_upload_error |= layers_enabled || stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID;\n\t\treturn 0;"
        source_text "${source_text}")
    string(REPLACE "\t\tLog::Message(Log::LT_ERROR, \"Failed to request buffer(s)\");"
        "\t\tgeometry_upload_error |= layers_enabled || stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID;\n\t\tLog::Message(Log::LT_ERROR, \"Failed to request buffer(s)\");"
        source_text "${source_text}")
    string(REPLACE "\t\tLog::Message(Log::LT_ERROR, \"Failed to map transfer buffer(s): %s\", SDL_GetError());"
        "\t\tgeometry_upload_error |= layers_enabled || stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID;\n\t\tLog::Message(Log::LT_ERROR, \"Failed to map transfer buffer(s): %s\", SDL_GetError());\n\t\tif (vertex_data) SDL_UnmapGPUTransferBuffer(device, geometry->vertex_buffer->transfer_buffer);\n\t\tif (index_data) SDL_UnmapGPUTransferBuffer(device, geometry->index_buffer->transfer_buffer);"
        source_text "${source_text}")

    # Route ordinary and stencil geometry through one buffer-binding method.
    string(FIND "${source_text}" "void RenderInterface_SDL_GPU::RenderGeometryCommand::Update" start)
    string(FIND "${source_text}" "void RenderInterface_SDL_GPU::RenderGeometry(CompiledGeometryHandle" end)
    if(start LESS 0 OR end LESS start)
        message(FATAL_ERROR "Unable to locate the SDL GPU geometry command in the pinned backend.")
    endif()
    string(SUBSTRING "${source_text}" 0 ${start} prefix)
    string(SUBSTRING "${source_text}" ${end} -1 suffix)
    string(CONCAT source_text "${prefix}" [=[void RenderInterface_SDL_GPU::RenderGeometryCommand::Update(RenderInterface_SDL_GPU& renderer)
{
	if (renderer.clip_enabled && (renderer.clip_reference == 0 || renderer.clip_reference > 255))
		return;
	const auto pipeline = renderer.clip_enabled ?
		(texture ? renderer.masked_texture_pipeline : renderer.masked_color_pipeline) :
		(texture ? renderer.texture_pipeline : renderer.color_pipeline);
	renderer.DrawGeometry(handle, translation, texture, pipeline, static_cast<uint8_t>(renderer.clip_reference));
}

]=] "${suffix}" "\n#include \"sdlgpu_stencil.hpp\"\n")
    rmlui_add_sdlgpu_layers(header_text source_text)
    rmlui_add_sdlgpu_gradients(header_text source_text)
    rmlui_embed_sdlgpu_shaders("${output_path}/shaders" color_transform spatial_filter gradient creation)
    file(MAKE_DIRECTORY "${output_path}")
    file(CONFIGURE OUTPUT "${output_path}/RmlUi_Renderer_SDL_GPU.h" CONTENT "${header_text}" @ONLY)
    file(CONFIGURE OUTPUT "${output_path}/RmlUi_Renderer_SDL_GPU.cpp" CONTENT "${source_text}" @ONLY)
endfunction()
