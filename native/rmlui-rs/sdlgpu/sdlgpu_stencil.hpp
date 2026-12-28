#pragma once

void RenderInterface_SDL_GPU::CreateStencilPipelines(SDL_GPUGraphicsPipelineCreateInfo info, SDL_GPUColorTargetDescription target,
    SDL_GPUShader* color, SDL_GPUShader* texture) {
    auto& stencil = info.depth_stencil_state;
    stencil.enable_stencil_test = true;
    stencil.compare_mask = 0xff;
    stencil.front_stencil_state = {SDL_GPU_STENCILOP_KEEP, SDL_GPU_STENCILOP_KEEP, SDL_GPU_STENCILOP_KEEP, SDL_GPU_COMPAREOP_EQUAL};
    stencil.back_stencil_state = stencil.front_stencil_state;
    info.fragment_shader = color;
    masked_color_pipeline = SDL_CreateGPUGraphicsPipeline(device, &info);
    info.fragment_shader = texture;
    masked_texture_pipeline = SDL_CreateGPUGraphicsPipeline(device, &info);

    target.blend_state.enable_blend = false;
    target.blend_state.enable_color_write_mask = true;
    target.blend_state.color_write_mask = 0;
    info.target_info.color_target_descriptions = &target;
    info.fragment_shader = color;
    stencil.write_mask = 0xff;
    stencil.front_stencil_state.pass_op = SDL_GPU_STENCILOP_REPLACE;
    stencil.front_stencil_state.compare_op = SDL_GPU_COMPAREOP_ALWAYS;
    stencil.back_stencil_state = stencil.front_stencil_state;
    replace_stencil_pipeline = SDL_CreateGPUGraphicsPipeline(device, &info);
    stencil.front_stencil_state.pass_op = SDL_GPU_STENCILOP_INCREMENT_AND_CLAMP;
    stencil.front_stencil_state.compare_op = SDL_GPU_COMPAREOP_EQUAL;
    stencil.back_stencil_state = stencil.front_stencil_state;
    intersect_stencil_pipeline = SDL_CreateGPUGraphicsPipeline(device, &info);
}

void RenderInterface_SDL_GPU::ReleaseStencilResources() {
    if (stencil_texture) SDL_ReleaseGPUTexture(device, stencil_texture);
    if (masked_color_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, masked_color_pipeline);
    if (masked_texture_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, masked_texture_pipeline);
    if (replace_stencil_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, replace_stencil_pipeline);
    if (intersect_stencil_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, intersect_stencil_pipeline);
}

void RenderInterface_SDL_GPU::PrepareStencilFrame(uint32_t width, uint32_t height) {
    if (stencil_format == SDL_GPU_TEXTUREFORMAT_INVALID) return;
    if (!stencil_texture || width != stencil_width || height != stencil_height) {
        SDL_GPUTextureCreateInfo desc{};
        desc.type = SDL_GPU_TEXTURETYPE_2D;
        desc.format = stencil_format;
        desc.usage = SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET;
        desc.width = width;
        desc.height = height;
        desc.layer_count_or_depth = 1;
        desc.num_levels = 1;
        desc.sample_count = SDL_GPU_SAMPLECOUNT_1;
        auto* next_texture = SDL_CreateGPUTexture(device, &desc);
        if (!next_texture) throw std::runtime_error("Failed to create the SDL GPU stencil attachment.");
        if (stencil_texture) SDL_ReleaseGPUTexture(device, stencil_texture);
        stencil_texture = next_texture;
        stencil_width = width;
        stencil_height = height;
    }
    clip_enabled = false;
    stencil_pass_error = false;
    clip_reference = 0;
    first_stencil_pass = true;
    clear_stencil = true;
    clear_stencil_value = 0;
}

SDL_GPUDepthStencilTargetInfo RenderInterface_SDL_GPU::StencilTarget() {
    SDL_GPUDepthStencilTargetInfo result{};
    result.texture = stencil_texture;
    result.load_op = SDL_GPU_LOADOP_DONT_CARE;
    result.store_op = SDL_GPU_STOREOP_DONT_CARE;
    result.stencil_load_op = clear_stencil ? SDL_GPU_LOADOP_CLEAR : SDL_GPU_LOADOP_LOAD;
    result.stencil_store_op = SDL_GPU_STOREOP_STORE;
    result.clear_stencil = clear_stencil_value;
    result.cycle = first_stencil_pass;
    return result;
}

bool RenderInterface_SDL_GPU::DrawGeometry(CompiledGeometryHandle handle, Vector2f translation, TextureHandle texture,
    SDL_GPUGraphicsPipeline* pipeline, uint8_t stencil_reference, float opacity) {
    if (handle == 0 || layer_error || stencil_pass_error || geometry_upload_error || !BeginRenderPass()) return false;
    auto* geometry = reinterpret_cast<GeometryView*>(handle);
    SDL_BindGPUGraphicsPipeline(render_pass, pipeline);
    if (opacity_filter_pipeline && pipeline == opacity_filter_pipeline)
        SDL_SetGPUBlendConstants(render_pass, {opacity, opacity, opacity, opacity});
    if (stencil_texture && clip_enabled) SDL_SetGPUStencilReference(render_pass, stencil_reference);
    if (texture) {
        SDL_GPUTextureSamplerBinding binding{};
        binding.texture = reinterpret_cast<SDL_GPUTexture*>(texture);
        binding.sampler = linear_sampler;
        SDL_BindGPUFragmentSamplers(render_pass, 0, &binding, 1);
    }
    const SDL_GPUBufferBinding vertex_binding{geometry->vertex_buffer->buffer, 0};
    const SDL_GPUBufferBinding index_binding{geometry->index_buffer->buffer, 0};
    SDL_BindGPUVertexBuffers(render_pass, 0, &vertex_binding, 1);
    SDL_BindGPUIndexBuffer(render_pass, &index_binding, SDL_GPU_INDEXELEMENTSIZE_32BIT);
    SDL_SetGPUScissor(render_pass, &scissor);
    SDL_PushGPUVertexUniformData(command_buffer, 0, &transform, sizeof(transform));
    SDL_PushGPUVertexUniformData(command_buffer, 1, &translation, sizeof(translation));
    SDL_DrawGPUIndexedPrimitives(render_pass, geometry->num_indices, 1, 0, 0, 0);
    return true;
}

void RenderInterface_SDL_GPU::EnableClipMask(bool enable) {
    if (stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID)
        commands.push_back(Rml::MakeUnique<EnableClipMaskCommand>(enable));
}

void RenderInterface_SDL_GPU::RenderToClipMask(ClipMaskOperation operation, CompiledGeometryHandle handle, Vector2f translation) {
    if (stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID)
        commands.push_back(Rml::MakeUnique<RenderClipMaskCommand>(operation, handle, translation));
}

void RenderInterface_SDL_GPU::DrawClipMask(ClipMaskOperation operation, CompiledGeometryHandle handle, Vector2f translation) {
    if (!clip_enabled || geometry_upload_error) return;
    if (operation == ClipMaskOperation::Intersect) {
        if (clip_reference == 0 || clip_reference >= 255) {
            // Stencil saturation must not let geometry escape a clip that cannot be represented.
            clip_reference = 0;
            return;
        }
        if (DrawGeometry(handle, translation, 0, intersect_stencil_pipeline, static_cast<uint8_t>(clip_reference))) {
            ++clip_reference;
        } else {
            clip_reference = 0;
            stencil_pass_error = true;
        }
        return;
    }

    const bool inverse = operation == ClipMaskOperation::SetInverse;
    if (render_pass) {
        SDL_EndGPURenderPass(render_pass);
        render_pass = nullptr;
    }
    clear_stencil = true;
    clear_stencil_value = inverse ? 1 : 0;
    if (DrawGeometry(handle, translation, 0, replace_stencil_pipeline, inverse ? 0 : 1)) {
        clip_reference = 1;
    } else {
        clip_reference = 0;
        clear_stencil_value = 0;
        stencil_pass_error = true;
    }
}
