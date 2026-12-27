#pragma once
#include "export.hpp"
#include "RmlUi_Renderer_DX11.cpp"
#include "safe_tga.hpp"

class SafeDX11 final : public RenderInterface_DX11 {
public:
    explicit SafeDX11(ID3D11Device* device) : RenderInterface_DX11(device) {}
    Rml::TextureHandle LoadTexture(Rml::Vector2i& size, const Rml::String& source) override {
        return sharp::load_tga(*this, size, source);
    }
};

SHARP_RENDERER_EXPORT Rml::RenderInterface* sharp_dx11_create(ID3D11Device* device) noexcept {
    if (!device) return nullptr;
    ID3D11Device1* device1 = nullptr;
    if (FAILED(device->QueryInterface(__uuidof(ID3D11Device1), reinterpret_cast<void**>(&device1)))) return nullptr;
    device1->Release();
    try { return new SafeDX11(device); } catch (...) { return nullptr; }
}
SHARP_RENDERER_EXPORT void sharp_dx11_destroy(RenderInterface_DX11* renderer) noexcept { delete renderer; }
SHARP_RENDERER_EXPORT int sharp_dx11_begin(RenderInterface_DX11* renderer, int width, int height) noexcept {
    try { renderer->SetViewport(width, height); renderer->BeginFrame(); return 1; } catch (...) { return 0; }
}
SHARP_RENDERER_EXPORT int sharp_dx11_end(RenderInterface_DX11* renderer, ID3D11RenderTargetView* target) noexcept {
    if (!target) return 0;
    try { renderer->EndFrame(target); return 1; } catch (...) { return 0; }
}
