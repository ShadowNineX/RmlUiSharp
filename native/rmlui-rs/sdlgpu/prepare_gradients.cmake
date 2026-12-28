# Add decorator shaders to the same pinned source used by the base, stencil and layer paths.
function(rmlui_add_sdlgpu_gradients header source)
    set(h "${${header}}")
    set(c "${${source}}")
    string(REPLACE "#include <stdexcept>" "#include <stdexcept>\n#include \"shaders/gradient_compiled.hpp\"\n#include \"shaders/creation_compiled.hpp\"" c "${c}")
    string(REPLACE "\tShaderTypeCount," "\tShaderTypeGradient,\n\tShaderTypeCreation,\n\tShaderTypeCount," c "${c}")
    string(REPLACE "1, 1, SDL_GPU_SHADERSTAGE_FRAGMENT}};"
        "1, 1, SDL_GPU_SHADERSTAGE_FRAGMENT},\n\t{{X(sdl_gradient_spirv), X(sdl_gradient_msl), X(sdl_gradient_dxil)}, 1, 0, SDL_GPU_SHADERSTAGE_FRAGMENT},\n\t{{X(sdl_creation_spirv), X(sdl_creation_msl), X(sdl_creation_dxil)}, 1, 0, SDL_GPU_SHADERSTAGE_FRAGMENT}};" c "${c}")
    string(REPLACE "#pragma once" "#pragma once\n#include \"sdlgpu_gradient_data.hpp\"" h "${h}")
    string(REPLACE "\nprivate:" [=[
    Rml::CompiledShaderHandle CompileShader(const Rml::String& name, const Rml::Dictionary& parameters) override;
    void RenderShader(Rml::CompiledShaderHandle shader, Rml::CompiledGeometryHandle geometry,
        Rml::Vector2f translation, Rml::TextureHandle texture) override;
    void ReleaseShader(Rml::CompiledShaderHandle shader) override;

private:
    SDL_GPUGraphicsPipeline* gradient_pipeline = nullptr;
    SDL_GPUGraphicsPipeline* masked_gradient_pipeline = nullptr;
    SDL_GPUGraphicsPipeline* creation_pipeline = nullptr;
    SDL_GPUGraphicsPipeline* masked_creation_pipeline = nullptr;
    Rml::UnorderedMap<Rml::CompiledShaderHandle, Rml::SharedPtr<const SdlGpuDecoratorShader>> decorator_shaders;
    void CreateDecoratorPipelines(SDL_GPUGraphicsPipelineCreateInfo info, SDL_GPUShader* shader,
        SDL_GPUGraphicsPipeline*& normal, SDL_GPUGraphicsPipeline*& masked);
    Rml::CompiledShaderHandle RegisterDecoratorShader(SdlGpuDecoratorShader shader);
    void DrawDecoratorShader(const SdlGpuDecoratorShader& shader, Rml::CompiledGeometryHandle geometry, Rml::Vector2f translation, float phase);
]=] h "${h}")
    string(REPLACE "\n\tstruct EnableClipMaskCommand : Command" [=[
    struct DecoratorShaderCommand : Command {
        DecoratorShaderCommand(Rml::SharedPtr<const SdlGpuDecoratorShader> shader, Rml::CompiledGeometryHandle geometry,
            Rml::Vector2f translation, float phase)
            : shader(std::move(shader)), geometry(geometry), translation(translation), phase(phase) {}
        void Update(RenderInterface_SDL_GPU& renderer) override { renderer.DrawDecoratorShader(*shader, geometry, translation, phase); }
        Rml::SharedPtr<const SdlGpuDecoratorShader> shader;
        Rml::CompiledGeometryHandle geometry;
        Rml::Vector2f translation;
        float phase;
    };

	struct EnableClipMaskCommand : Command]=] h "${h}")

    string(REPLACE "\tSDL_ReleaseGPUShader(device, vert_shader);"
        "\tif (auto* gradient_shader = CreateShaderFromMemory(device, ShaderTypeGradient))\n\t{\n\t\tCreateDecoratorPipelines(info, gradient_shader, gradient_pipeline, masked_gradient_pipeline);\n\t\tSDL_ReleaseGPUShader(device, gradient_shader);\n\t}\n\tif (auto* creation_shader = CreateShaderFromMemory(device, ShaderTypeCreation))\n\t{\n\t\tCreateDecoratorPipelines(info, creation_shader, creation_pipeline, masked_creation_pipeline);\n\t\tSDL_ReleaseGPUShader(device, creation_shader);\n\t}\n\tSDL_ReleaseGPUShader(device, vert_shader);" c "${c}")
    string(REPLACE "\tCreatePipelines();"
        "\tCreatePipelines();\n\tif (!gradient_pipeline || !creation_pipeline || (stencil_format != SDL_GPU_TEXTUREFORMAT_INVALID && (!masked_gradient_pipeline || !masked_creation_pipeline)))\n\t{\n\t\tShutdown();\n\t\tthrow std::runtime_error(\"Failed to create SDL GPU decorator pipelines.\");\n\t}" c "${c}")
    string(REPLACE "\tReleaseStencilResources();"
        "\tReleaseStencilResources();\n\tif (gradient_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, gradient_pipeline);\n\tif (masked_gradient_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, masked_gradient_pipeline);\n\tif (creation_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, creation_pipeline);\n\tif (masked_creation_pipeline) SDL_ReleaseGPUGraphicsPipeline(device, masked_creation_pipeline);" c "${c}")
    set(${header} "${h}" PARENT_SCOPE)
    set(${source} "${c}\n#include \"sdlgpu_gradients.hpp\"\n" PARENT_SCOPE)
endfunction()
