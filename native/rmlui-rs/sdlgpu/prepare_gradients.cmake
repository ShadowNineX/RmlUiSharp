# Add the gradient interface to the same pinned source used by the base, stencil and layer paths.
function(rmlui_add_sdlgpu_gradients header source)
    set(h "${${header}}")
    set(c "${${source}}")
    string(REPLACE "#include <stdexcept>" "#include <stdexcept>\n#include \"shaders/gradient_compiled.hpp\"" c "${c}")
    string(REPLACE "\tShaderTypeCount," "\tShaderTypeGradient,\n\tShaderTypeCount," c "${c}")
    string(REPLACE "1, 1, SDL_GPU_SHADERSTAGE_FRAGMENT}};"
        "1, 1, SDL_GPU_SHADERSTAGE_FRAGMENT},\n\t{{X(sdl_gradient_spirv), X(sdl_gradient_msl), X(sdl_gradient_dxil)}, 1, 0, SDL_GPU_SHADERSTAGE_FRAGMENT}};" c "${c}")
    string(REPLACE "#pragma once" "#pragma once\n#include \"sdlgpu_gradient_data.hpp\"" h "${h}")
    string(REPLACE "\nprivate:" [=[
    Rml::CompiledShaderHandle CompileShader(const Rml::String& name, const Rml::Dictionary& parameters) override;
    void RenderShader(Rml::CompiledShaderHandle shader, Rml::CompiledGeometryHandle geometry,
        Rml::Vector2f translation, Rml::TextureHandle texture) override;
    void ReleaseShader(Rml::CompiledShaderHandle shader) override;

private:
    SDL_GPUGraphicsPipeline* gradient_pipeline = nullptr;
    SDL_GPUGraphicsPipeline* masked_gradient_pipeline = nullptr;
    Rml::UnorderedMap<Rml::CompiledShaderHandle, Rml::SharedPtr<const SdlGpuGradient>> gradient_shaders;
    void CreateGradientPipelines(SDL_GPUGraphicsPipelineCreateInfo info, SDL_GPUShader* shader);
    void DrawGradient(const SdlGpuGradient& shader, Rml::CompiledGeometryHandle geometry, Rml::Vector2f translation);
]=] h "${h}")
    string(REPLACE "\n\tstruct EnableClipMaskCommand : Command" [=[
    struct GradientCommand : Command {
        GradientCommand(Rml::SharedPtr<const SdlGpuGradient> shader, Rml::CompiledGeometryHandle geometry, Rml::Vector2f translation)
            : shader(std::move(shader)), geometry(geometry), translation(translation) {}
        void Update(RenderInterface_SDL_GPU& renderer) override { renderer.DrawGradient(*shader, geometry, translation); }
        Rml::SharedPtr<const SdlGpuGradient> shader;
        Rml::CompiledGeometryHandle geometry;
        Rml::Vector2f translation;
    };

	struct EnableClipMaskCommand : Command]=] h "${h}")

    string(REPLACE "\tSDL_ReleaseGPUShader(device, vert_shader);"
        "\tif (auto* gradient_shader = CreateShaderFromMemory(device, ShaderTypeGradient))\n\t{\n\t\tCreateGradientPipelines(info, gradient_shader);\n\t\tSDL_ReleaseGPUShader(device, gradient_shader);\n\t}\n\tSDL_ReleaseGPUShader(device, vert_shader);" c "${c}")
    string(REPLACE "\tCreatePipelines();"
        "\tCreatePipelines();\n\tif (!gradient_pipeline || (stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID && !masked_gradient_pipeline))\n\t{\n\t\tShutdown();\n\t\tthrow std::runtime_error(\"Failed to create SDL GPU gradient pipelines.\");\n\t}" c "${c}")
    string(REPLACE "\tReleaseStencilResources();"
        "\tReleaseStencilResources();\n\tif (gradient_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, gradient_pipeline);\n\tif (masked_gradient_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, masked_gradient_pipeline);" c "${c}")
    set(${header} "${h}" PARENT_SCOPE)
    set(${source} "${c}\n#include \"sdlgpu_gradients.hpp\"\n" PARENT_SCOPE)
endfunction()
