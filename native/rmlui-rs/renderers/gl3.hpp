#pragma once
#include "export.hpp"
#include "RmlUi_Renderer_GL3.cpp"
#include "safe_tga.hpp"

class SafeGL3 final : public RenderInterface_GL3 {
public:
    GLint previous_program = 0;
    Rml::TextureHandle LoadTexture(Rml::Vector2i& size, const Rml::String& source) override {
        return sharp::load_tga(*this, size, source);
    }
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
    // GL3's final pass leaves its shader bound. GL2 needs fixed-function
    // drawing, and a host application may also have bound its own shader.
    auto& program = static_cast<SafeGL3*>(renderer)->previous_program;
    glGetIntegerv(GL_CURRENT_PROGRAM, &program);
    try {
        renderer->SetViewport(width, height, x, y);
        renderer->BeginFrame();
        return 1;
    } catch (...) { glUseProgram(program); return 0; }
}
SHARP_RENDERER_EXPORT int sharp_gl3_end(RenderInterface_GL3* renderer) noexcept {
    int success = 1;
    try { renderer->EndFrame(); } catch (...) { success = 0; }
    glUseProgram(static_cast<SafeGL3*>(renderer)->previous_program);
    return success;
}
