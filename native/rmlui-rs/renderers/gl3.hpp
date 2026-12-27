#pragma once
#include "export.hpp"
#include "RmlUi_Renderer_GL3.cpp"
#include "safe_tga.hpp"

class SafeGL3 final : public RenderInterface_GL3 {
public:
    Rml::TextureHandle LoadTexture(Rml::Vector2i& size, const Rml::String& source) override {
        return sharp::load_tga(*this, size, source);
    }
};

SHARP_RENDERER_EXPORT Rml::RenderInterface* sharp_gl3_create() noexcept {
    try {
        if (!RmlGL3::Initialize()) return nullptr;
        // GLAD can load a legacy context successfully. The upstream renderer
        // then calls 3.3 entry points and compiles GLSL 330 shaders.
        if (!GLAD_GL_VERSION_3_3) { RmlGL3::Shutdown(); return nullptr; }
        auto* renderer = new SafeGL3();
        if (!*renderer) { delete renderer; RmlGL3::Shutdown(); return nullptr; }
        return renderer;
    } catch (...) { RmlGL3::Shutdown(); return nullptr; }
}
SHARP_RENDERER_EXPORT void sharp_gl3_destroy(RenderInterface_GL3* renderer) noexcept {
    delete renderer;
    RmlGL3::Shutdown();
}
SHARP_RENDERER_EXPORT int sharp_gl3_begin(RenderInterface_GL3* renderer, int width, int height, int x, int y) noexcept {
    try { renderer->SetViewport(width, height, x, y); renderer->BeginFrame(); return 1; } catch (...) { return 0; }
}
SHARP_RENDERER_EXPORT int sharp_gl3_end(RenderInterface_GL3* renderer) noexcept {
    try { renderer->EndFrame(); return 1; } catch (...) { return 0; }
}
