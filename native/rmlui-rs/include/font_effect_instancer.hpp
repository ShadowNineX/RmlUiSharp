#pragma once
#include "effect_instancer.hpp"
#include <RmlUi/Core/FontEffect.h>
#include <cstring>

namespace sharp {
struct FontEffectConfiguration { Rml::Colourb color; int32_t layer, unique_texture; uint32_t generation; };
struct GlyphMetrics { int32_t x, y, width, height; };
struct GlyphView {
    const uint8_t* bitmap;
    int32_t bearing_x, bearing_y, advance, width, height, format;
    explicit GlyphView(const Rml::FontGlyph& glyph) : bitmap(glyph.bitmap_data), bearing_x(glyph.bearing.x),
        bearing_y(glyph.bearing.y), advance(glyph.advance), width(glyph.bitmap_dimensions.x), height(glyph.bitmap_dimensions.y),
        format(int32_t(glyph.color_format)) {}
};
struct CustomFontEffectCallbacks {
    int64_t (*create)(int64_t, const EffectPropertyView*, decltype(&EffectPropertyView::read), FontEffectConfiguration*);
    void (*release)(int64_t);
    int (*metrics)(int64_t, const GlyphView*, GlyphMetrics*);
    int (*generate)(int64_t, const GlyphView*, uint8_t*, int32_t, int32_t, int32_t);
};
class ManagedFontEffect final : public Rml::FontEffect {
    const CustomFontEffectCallbacks cb;
    const int64_t token;
    const bool unique_texture;
public:
    ManagedFontEffect(CustomFontEffectCallbacks cb, int64_t token, FontEffectConfiguration config)
        : cb(cb), token(token), unique_texture(config.unique_texture != 0) {
        SetColour(config.color);
        SetLayer(Rml::FontEffect::Layer(config.layer));
        // The guarded RCSS parser folds this generation into its type and property hash.
        SetFingerprint(config.generation);
    }
    ~ManagedFontEffect() override { cb.release(token); }
    bool HasUniqueTexture() const override { return unique_texture; }
    bool GetGlyphMetrics(Rml::Vector2i& origin, Rml::Vector2i& dimensions, const Rml::FontGlyph& glyph) const override {
        const GlyphView view(glyph);
        GlyphMetrics metrics{origin.x, origin.y, dimensions.x, dimensions.y};
        if (!cb.metrics(token, &view, &metrics)) return false;
        origin = {metrics.x, metrics.y};
        if (unique_texture) dimensions = {metrics.width, metrics.height};
        return true;
    }
    void GenerateGlyphTexture(Rml::byte* destination, Rml::Vector2i size, int stride, const Rml::FontGlyph& glyph) const override {
        if (!destination || size.x <= 0 || size.y <= 0 || size.x > 4096 || size.y > 4096 || stride < size.x * 4) return;
        const GlyphView view(glyph);
        // Clear only the active glyph rectangle; adjacent glyphs share the same atlas.
        const auto clear = [&] {
            for (int y = 0; y < size.y; ++y) std::memset(destination + size_t(y) * stride, 0, size_t(size.x) * 4);
        };
        clear();
        if (!cb.generate(token, &view, destination, size.x, size.y, stride)) clear();
    }
};
class ManagedFontEffectInstancer final : public ManagedEffectInstancer<Rml::FontEffectInstancer> {
    const int64_t token;
    const CustomFontEffectCallbacks cb;
public:
    ManagedFontEffectInstancer(int64_t token, CustomFontEffectCallbacks cb, const EffectPropertyDescriptor* props, size_t count, int shorthand)
        : ManagedEffectInstancer("font-effect", props, count, shorthand), token(token), cb(cb) {
        if (token <= 0 || !cb.create || !cb.release || !cb.metrics || !cb.generate)
            throw std::invalid_argument("Invalid managed font effect callbacks.");
    }
    Rml::SharedPtr<Rml::FontEffect> InstanceFontEffect(const Rml::String&, const Rml::PropertyDictionary& properties) override {
        EffectPropertyView view{properties, names};
        FontEffectConfiguration config{};
        const auto instance = cb.create(token, &view, EffectPropertyView::read, &config);
        if (instance <= 0) return nullptr;
        try { return Rml::MakeShared<ManagedFontEffect>(cb, instance, config); }
        catch (...) { cb.release(instance); throw; }
    }
};
} // namespace sharp
