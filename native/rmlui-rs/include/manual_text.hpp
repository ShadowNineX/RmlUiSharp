#pragma once

#include "host.hpp"
#include <RmlUi/Core/Geometry.h>
#include <RmlUi/Core/StringUtilities.h>
#include <cmath>

namespace sharp {

inline int draw_manual_text(Rml::Element& element, Rml::RenderManager& manager, const char* text, size_t text_size,
                            const char* family, size_t family_size, int size, int style, int weight,
                            const char* language, size_t language_size, int direction, int kerning, float spacing,
                            float x, float y, Rml::Colourb color, float opacity, bool use_element_effects,
                            int& advance) noexcept {
    try {
        const auto translation = element.GetAbsoluteOffset(Rml::BoxArea::Content);
        if (!std::isfinite(translation.x) || !std::isfinite(translation.y)) return -1;

        auto* engine = Rml::GetFontEngineInterface();
        const bool bundled_engine = !dynamic_cast<Fonts*>(engine);
        if (bundled_engine && size > 4096) return -1;
        const auto face = engine->GetFontFaceHandle(Rml::StringUtilities::ToLower(Rml::String(family, family_size)),
            Rml::Style::FontStyle(style), Rml::Style::FontWeight(weight), size);
        if (!face) return 0;

        const auto tag = language_size ? Rml::String(language, language_size) : Rml::String();
        const Rml::TextShapingContext shaping{tag, Rml::Style::Direction(direction), Rml::Style::FontKerning(kerning), spacing};
        const auto run = text_size ? Rml::StringView(text, text + text_size) : Rml::StringView("");
        // FreeType ordinarily discovers new glyphs during layout, before packing the atlas at generation time.
        if (bundled_engine) engine->GetStringWidth(face, run, shaping);

        Rml::FontEffectsHandle effects = {};
        if (use_element_effects && element.GetComputedValues().has_font_effect()) {
            if (const auto* property = element.GetProperty(Rml::PropertyId::FontEffect)) {
                if (const auto list = property->Get<Rml::FontEffectsPtr>())
                    effects = engine->PrepareFontEffects(face, list->list);
            }
        }
        if (effects == font_effects_retry) return 0;

        Rml::TexturedMeshList meshes;
        advance = engine->GenerateString(manager, face, effects, run, {x, y}, color.ToPremultiplied(opacity), opacity, shaping, meshes);
        // Keep texture views within this draw. The font engine can rebuild its atlas on the next run.
        for (auto& mesh : meshes) {
            if (!mesh.mesh.indices.empty())
                manager.MakeGeometry(std::move(mesh.mesh)).Render(translation, mesh.texture);
        }
        return 1;
    } catch (...) { return -1; }
}

} // namespace sharp
