#pragma once
#include "export.hpp"
#include "RmlUi_Renderer_DX11.cpp"
#include "safe_tga.hpp"

class SafeDX11 final : public RenderInterface_DX11 {
public:
    explicit SafeDX11(ID3D11Device* device) : RenderInterface_DX11(device) {
        device->GetImmediateContext(&context_);
    }
    ~SafeDX11() override {
        ReleaseHostOutputs();
        Dx11CleanupResourceIfCreated(context_);
    }
    Rml::TextureHandle LoadTexture(Rml::Vector2i& size, const Rml::String& source) override {
        return sharp::load_tga(*this, size, source);
    }

    void BeginHostFrame(int width, int height) {
        context_->OMGetRenderTargets(D3D11_SIMULTANEOUS_RENDER_TARGET_COUNT, host_color_, &host_depth_);
        context_->PSGetShaderResources(0, 1, &host_texture_);
        try {
            SetViewport(width, height);
            BeginFrame();
        } catch (...) {
            RestoreHostOutputs();
            throw;
        }
    }

    void EndHostFrame(ID3D11RenderTargetView* target) {
        try {
            EndFrame(target);
        } catch (...) {
            RestoreHostOutputs();
            throw;
        }
        RestoreHostOutputs();
    }

private:
    void RestoreHostOutputs() noexcept {
        context_->OMSetRenderTargets(D3D11_SIMULTANEOUS_RENDER_TARGET_COUNT, host_color_, host_depth_);
        // Restore slot zero after unbinding the UI destination, which may have been a host input before BeginFrame.
        context_->PSSetShaderResources(0, 1, &host_texture_);
        ReleaseHostOutputs();
    }

    void ReleaseHostOutputs() noexcept {
        for (auto*& color : host_color_) Dx11CleanupResourceIfCreated(color);
        Dx11CleanupResourceIfCreated(host_depth_);
        Dx11CleanupResourceIfCreated(host_texture_);
    }

    ID3D11DeviceContext* context_ = nullptr;
    ID3D11RenderTargetView* host_color_[D3D11_SIMULTANEOUS_RENDER_TARGET_COUNT] = {};
    ID3D11DepthStencilView* host_depth_ = nullptr;
    ID3D11ShaderResourceView* host_texture_ = nullptr;
};

SHARP_RENDERER_EXPORT Rml::RenderInterface* sharp_dx11_create(ID3D11Device* device) noexcept {
    if (!device) return nullptr;
    ID3D11Device1* device1 = nullptr;
    if (FAILED(device->QueryInterface(__uuidof(ID3D11Device1), reinterpret_cast<void**>(&device1)))) return nullptr;
    device1->Release();
    try { return new SafeDX11(device); } catch (...) { return nullptr; }
}
SHARP_RENDERER_EXPORT void sharp_dx11_destroy(SafeDX11* renderer) noexcept { delete renderer; }
SHARP_RENDERER_EXPORT int sharp_dx11_begin(SafeDX11* renderer, int width, int height) noexcept {
    try { renderer->BeginHostFrame(width, height); return 1; } catch (...) { return 0; }
}
SHARP_RENDERER_EXPORT int sharp_dx11_end(SafeDX11* renderer, ID3D11RenderTargetView* target) noexcept {
    if (!target) return 0;
    try { renderer->EndHostFrame(target); return 1; } catch (...) { return 0; }
}
