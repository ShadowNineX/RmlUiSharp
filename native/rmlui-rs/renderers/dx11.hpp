#pragma once
#include "export.hpp"
#include "RmlUi_Renderer_DX11.h"
#include "safe_tga.hpp"
#include <cmath>
#include <stdexcept>
#include <wrl/client.h>

namespace sharp {
inline void copy_or_resolve_dx11(ID3D11DeviceContext* context, ID3D11Texture2D* destination, ID3D11Texture2D* source) {
    if (!destination || !source) throw std::runtime_error("Missing Direct3D 11 render target.");
    D3D11_TEXTURE2D_DESC description{};
    source->GetDesc(&description);
    if (description.SampleDesc.Count > 1)
        context->ResolveSubresource(destination, 0, source, 0, description.Format);
    else
        context->CopySubresourceRegion(destination, 0, 0, 0, 0, source, 0, nullptr);
}
} // namespace sharp

#include "RmlUi_Renderer_DX11_patched.cpp"

class SafeDX11 final : public RenderInterface_DX11 {
public:
    explicit SafeDX11(ID3D11Device* device) : RenderInterface_DX11(device) {
        device->GetImmediateContext(&context_);
    }
    ~SafeDX11() override {
        ReleaseHostState();
        Dx11CleanupResourceIfCreated(context_);
    }
    Rml::TextureHandle LoadTexture(Rml::Vector2i& size, const Rml::String& source) override {
        return sharp::load_tga(*this, size, source);
    }

    Rml::CompiledFilterHandle CompileFilter(const Rml::String& name, const Rml::Dictionary& parameters) override {
        const bool shadow = name == "drop-shadow";
        if (name != "blur" && !shadow)
            return RenderInterface_DX11::CompileFilter(name, parameters);

        const float sigma = Rml::Get(parameters, "sigma", shadow ? 0.f : 1.f);
        if (!std::isfinite(sigma) || sigma < 0.f) return {};
        if (shadow) {
            const auto offset = Rml::Get(parameters, "offset", Rml::Vector2f{});
            if (!std::isfinite(offset.x) || !std::isfinite(offset.y)) return {};
        }

        // Pinned DX11 narrows sigma to int before choosing up to ten half-resolution passes and a local sigma of at most three.
        // Higher finite radii saturate to the same effective blur, so clamp before the integer conversion.
        constexpr float max_sigma = 3.f * (1 << 10);
        if (sigma <= max_sigma) return RenderInterface_DX11::CompileFilter(name, parameters);
        auto bounded = parameters;
        bounded["sigma"] = Rml::Variant(max_sigma);
        return RenderInterface_DX11::CompileFilter(name, bounded);
    }

    int BeginHostFrame(int width, int height) {
        if (width <= 0 || width > D3D11_REQ_TEXTURE2D_U_OR_V_DIMENSION) return -1;
        if (height <= 0 || height > D3D11_REQ_TEXTURE2D_U_OR_V_DIMENSION) return -2;
        frame_failed_ = false;
        skipped_layers_ = 0;
        context_->OMGetRenderTargets(D3D11_SIMULTANEOUS_RENDER_TARGET_COUNT, host_color_, &host_depth_);
        context_->PSGetShaderResources(0, 1, &host_texture_);
        host_geometry_count_ = D3D11_SHADER_MAX_INTERFACES;
        context_->GSGetShader(&host_geometry_, host_geometry_classes_, &host_geometry_count_);
        // Upstream backs up the active geometry shader but draws the UI without replacing it.
        context_->GSSetShader(nullptr, nullptr, 0);
        try {
            SetViewport(width, height);
            BeginFrame();
        } catch (...) {
            RestoreHostState();
            throw;
        }
        return 1;
    }

    bool EndHostFrame(ID3D11RenderTargetView* target) {
        try {
            EndFrame(frame_failed_ ? nullptr : target);
        } catch (...) {
            RestoreHostState();
            throw;
        }
        RestoreHostState();
        return !frame_failed_;
    }

    Rml::LayerHandle PushLayer() override {
        if (!frame_failed_) {
            try { return RenderInterface_DX11::PushLayer(); }
            catch (...) { frame_failed_ = true; }
        }
        ++skipped_layers_;
        return {};
    }

    void PopLayer() override {
        // Keep RmlUi's logical stack balanced while dropping draws after an allocation error.
        if (skipped_layers_ > 0) --skipped_layers_;
        else RenderInterface_DX11::PopLayer();
    }

    void CompositeLayers(Rml::LayerHandle source, Rml::LayerHandle destination, Rml::BlendMode blend,
        Rml::Span<const Rml::CompiledFilterHandle> filters) override {
        if (frame_failed_) return;
        try { RenderInterface_DX11::CompositeLayers(source, destination, blend, filters); }
        catch (...) { frame_failed_ = true; }
    }

    Rml::TextureHandle SaveLayerAsTexture() override {
        if (frame_failed_) return {};
        try { return RenderInterface_DX11::SaveLayerAsTexture(); }
        catch (...) { frame_failed_ = true; return {}; }
    }

    Rml::CompiledFilterHandle SaveLayerAsMaskImage() override {
        if (frame_failed_) return {};
        try { return RenderInterface_DX11::SaveLayerAsMaskImage(); }
        catch (...) { frame_failed_ = true; return {}; }
    }

    void RenderGeometry(Rml::CompiledGeometryHandle geometry, Rml::Vector2f translation, Rml::TextureHandle texture) override {
        if (!frame_failed_) RenderInterface_DX11::RenderGeometry(geometry, translation, texture);
    }

    void RenderShader(Rml::CompiledShaderHandle shader, Rml::CompiledGeometryHandle geometry, Rml::Vector2f translation,
        Rml::TextureHandle texture) override {
        if (!frame_failed_) RenderInterface_DX11::RenderShader(shader, geometry, translation, texture);
    }

    void RenderToClipMask(Rml::ClipMaskOperation operation, Rml::CompiledGeometryHandle geometry, Rml::Vector2f translation) override {
        if (!frame_failed_) RenderInterface_DX11::RenderToClipMask(operation, geometry, translation);
    }

private:
    void RestoreHostState() noexcept {
        context_->OMSetRenderTargets(D3D11_SIMULTANEOUS_RENDER_TARGET_COUNT, host_color_, host_depth_);
        // Restore slot zero after unbinding the UI destination, which may have been a host input before BeginFrame.
        context_->PSSetShaderResources(0, 1, &host_texture_);
        context_->GSSetShader(host_geometry_, host_geometry_classes_, host_geometry_count_);
        ReleaseHostState();
    }

    void ReleaseHostState() noexcept {
        for (auto*& color : host_color_) Dx11CleanupResourceIfCreated(color);
        Dx11CleanupResourceIfCreated(host_depth_);
        Dx11CleanupResourceIfCreated(host_texture_);
        Dx11CleanupResourceIfCreated(host_geometry_);
        for (auto*& binding : host_geometry_classes_) Dx11CleanupResourceIfCreated(binding);
        host_geometry_count_ = 0;
    }

    ID3D11DeviceContext* context_ = nullptr;
    ID3D11RenderTargetView* host_color_[D3D11_SIMULTANEOUS_RENDER_TARGET_COUNT] = {};
    ID3D11DepthStencilView* host_depth_ = nullptr;
    ID3D11ShaderResourceView* host_texture_ = nullptr;
    ID3D11GeometryShader* host_geometry_ = nullptr;
    ID3D11ClassInstance* host_geometry_classes_[D3D11_SHADER_MAX_INTERFACES] = {};
    UINT host_geometry_count_ = 0;
    bool frame_failed_ = false;
    unsigned int skipped_layers_ = 0;
};

SHARP_RENDERER_EXPORT Rml::RenderInterface* sharp_dx11_create(ID3D11Device* device) noexcept {
    // The pinned renderer constructs Shader Model 5 programs unconditionally.
    if (!device || device->GetFeatureLevel() < D3D_FEATURE_LEVEL_11_0) return nullptr;
    ID3D11Device1* device1 = nullptr;
    if (FAILED(device->QueryInterface(__uuidof(ID3D11Device1), reinterpret_cast<void**>(&device1)))) return nullptr;
    device1->Release();
    try { return new SafeDX11(device); } catch (...) { return nullptr; }
}
SHARP_RENDERER_EXPORT void sharp_dx11_destroy(SafeDX11* renderer) noexcept { delete renderer; }
SHARP_RENDERER_EXPORT int sharp_dx11_begin(SafeDX11* renderer, int width, int height) noexcept {
    try { return renderer->BeginHostFrame(width, height); } catch (...) { return 0; }
}
SHARP_RENDERER_EXPORT int sharp_dx11_end(SafeDX11* renderer, ID3D11RenderTargetView* target) noexcept {
    if (!target) return 0;
    try { return renderer->EndHostFrame(target) ? 1 : 0; } catch (...) { return 0; }
}
