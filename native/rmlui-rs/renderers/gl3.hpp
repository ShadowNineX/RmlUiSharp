#pragma once
#include "export.hpp"
#include "RmlUi_Renderer_GL3.cpp"
#include "safe_tga.hpp"
#include "../include/filter_parameters.hpp"

class SafeGL3 final : public RenderInterface_GL3 {
public:
    void SaveFrameBindings() {
        glGetIntegerv(GL_CURRENT_PROGRAM, &previous_program);
        glGetIntegerv(GL_DRAW_FRAMEBUFFER_BINDING, &previous_draw_framebuffer);
        glGetIntegerv(GL_READ_FRAMEBUFFER_BINDING, &previous_read_framebuffer);
    }

    void RestoreFrameBindings() const {
        glUseProgram(previous_program);
        glBindFramebuffer(GL_DRAW_FRAMEBUFFER, previous_draw_framebuffer);
        glBindFramebuffer(GL_READ_FRAMEBUFFER, previous_read_framebuffer);
    }

    Rml::TextureHandle LoadTexture(Rml::Vector2i& size, const Rml::String& source) override {
        return sharp::load_tga(*this, size, source);
    }
    Rml::CompiledFilterHandle CompileFilter(const Rml::String& name, const Rml::Dictionary& parameters) override {
        const bool shadow = name == "drop-shadow";
        if (name != "blur" && !shadow) {
            if (!sharp::valid_named_builtin_filter(name, parameters)) return {};
            return RenderInterface_GL3::CompileFilter(name, parameters);
        }

        float sigma = shadow ? 0.f : 1.f;
        if (!sharp::read_render_number(Rml::GetIf(parameters, "sigma"), sigma) || sigma < 0.f) return {};
        if (shadow) {
            Rml::Vector2f offset;
            Rml::Colourb color;
            if (!sharp::read_render_vector2(Rml::GetIf(parameters, "offset"), offset) ||
                !sharp::read_filter_color(Rml::GetIf(parameters, "color"), color)) return {};
        }

        // The pinned renderer caps the local sigma at three and uses at most ten half-resolution passes.
        constexpr float max_sigma = 3.f * (1 << 10);
        if (sigma <= max_sigma) return RenderInterface_GL3::CompileFilter(name, parameters);
        auto bounded = parameters;
        bounded["sigma"] = Rml::Variant(max_sigma);
        return RenderInterface_GL3::CompileFilter(name, bounded);
    }

private:
    GLint previous_program = 0;
    GLint previous_draw_framebuffer = 0;
    GLint previous_read_framebuffer = 0;
};

// The session is thread-affine. All GL renderers use the same current context
// and share GLAD's process-wide loader until the last adapter is destroyed.
static unsigned gl3_instances = 0;

SHARP_RENDERER_EXPORT Rml::RenderInterface* sharp_gl3_create() noexcept {
    try {
        if (!gl3_instances && !RmlGL3::Initialize()) return nullptr;
        // GLAD can load a legacy context successfully. The upstream renderer
        // then calls 3.3 entry points and compiles GLSL 330 shaders.
        if (!GLAD_GL_VERSION_3_3) { RmlGL3::Shutdown(); return nullptr; }
        GLint program = 0;
        glGetIntegerv(GL_CURRENT_PROGRAM, &program);
        auto* renderer = new SafeGL3();
        glUseProgram(program);
        if (!*renderer) { delete renderer; if (!gl3_instances) RmlGL3::Shutdown(); return nullptr; }
        ++gl3_instances;
        return renderer;
    } catch (...) { if (!gl3_instances) RmlGL3::Shutdown(); return nullptr; }
}
SHARP_RENDERER_EXPORT void sharp_gl3_destroy(RenderInterface_GL3* renderer) noexcept {
    delete renderer;
    if (--gl3_instances == 0) RmlGL3::Shutdown();
}
SHARP_RENDERER_EXPORT int sharp_gl3_begin(RenderInterface_GL3* renderer, int width, int height, int x, int y) noexcept {
    auto* safe_renderer = static_cast<SafeGL3*>(renderer);
    safe_renderer->SaveFrameBindings();
    try {
        renderer->SetViewport(width, height, x, y);
        renderer->BeginFrame();
        return 1;
    } catch (...) { safe_renderer->RestoreFrameBindings(); return 0; }
}
SHARP_RENDERER_EXPORT int sharp_gl3_end(RenderInterface_GL3* renderer) noexcept {
    int success = 1;
    try { renderer->EndFrame(); } catch (...) { success = 0; }
    // Let upstream finish compositing to framebuffer 0 before handing both bindings back to the host.
    static_cast<SafeGL3*>(renderer)->RestoreFrameBindings();
    return success;
}
