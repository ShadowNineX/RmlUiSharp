#pragma once

#include <RmlUi/Core/StyleSheet.h>
#include <RmlUi/Core/StyleSheetContainer.h>
#include <algorithm>
#include <stdexcept>

namespace Rml {
class SharpMediaQueryInspector {
public:
    static size_t count(const StyleSheetContainer& container) { return container.media_blocks.size(); }
    static bool compiled(const StyleSheetContainer& container) { return container.compiled_style_sheet != nullptr; }
    static const MediaBlock& block(const StyleSheetContainer& container, size_t index) {
        return container.media_blocks.at(index);
    }
    static bool active(const StyleSheetContainer& container, int index) {
        const auto& indices = container.active_media_block_indices;
        return std::binary_search(indices.begin(), indices.end(), index);
    }
    static UniquePtr<StyleSheet> copy_style_sheet(const MediaBlock& block) {
        // Adding an empty sheet makes an upstream copy without introducing any rules or resources.
        auto copy = block.stylesheet->CombineStyleSheet(StyleSheet{});
        copy->BuildNodeIndex();
        return copy;
    }
};
} // namespace Rml

namespace sharp {
inline const char* media_feature_name(Rml::MediaQueryId id) {
    using Id = Rml::MediaQueryId;
    switch (id) {
    case Id::Width: return "width";
    case Id::MinWidth: return "min-width";
    case Id::MaxWidth: return "max-width";
    case Id::Height: return "height";
    case Id::MinHeight: return "min-height";
    case Id::MaxHeight: return "max-height";
    case Id::AspectRatio: return "aspect-ratio";
    case Id::MinAspectRatio: return "min-aspect-ratio";
    case Id::MaxAspectRatio: return "max-aspect-ratio";
    case Id::Resolution: return "resolution";
    case Id::MinResolution: return "min-resolution";
    case Id::MaxResolution: return "max-resolution";
    case Id::Orientation: return "orientation";
    case Id::Theme: return "theme";
    default: throw std::invalid_argument("Unknown native media feature.");
    }
}
} // namespace sharp
