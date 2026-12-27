#pragma once
#include "export.hpp"
#include "RmlUi_Renderer_GL2.cpp"
#include "safe_tga.hpp"

class SafeGL2 final : public RenderInterface_GL2 {
public:
    Rml::TextureHandle LoadTexture(Rml::Vector2i& size, const Rml::String& source) override {
        return sharp::load_tga(*this, size, source);
    }
};

SHARP_RENDERER_EXPORT Rml::RenderInterface* sharp_gl2_create() noexcept {
    try {
        const auto* version = glGetString(GL_VERSION);
        if (!version || version[0] < '2') return nullptr;
        return new SafeGL2();
    } catch (...) { return nullptr; }
}
SHARP_RENDERER_EXPORT void sharp_gl2_destroy(RenderInterface_GL2* renderer) noexcept { delete renderer; }
SHARP_RENDERER_EXPORT int sharp_gl2_begin(RenderInterface_GL2* renderer, int width, int height) noexcept {
    try { renderer->SetViewport(width, height); renderer->BeginFrame(); return 1; } catch (...) { return 0; }
}
SHARP_RENDERER_EXPORT int sharp_gl2_end(RenderInterface_GL2* renderer) noexcept {
    try { renderer->EndFrame(); return 1; } catch (...) { return 0; }
}
