#pragma once

#include <RmlUi/Core/CallbackTexture.h>
#include <RmlUi/Core/Header.h>
#include <cstddef>

namespace Rml {

class SharpFontAtlasAccess {
public:
    static std::size_t VisitSource(CallbackTextureSource& source, RenderManager& manager, bool release) {
        auto entry = source.textures.find(&manager);
        if (entry == source.textures.end() || !entry->second) return 0;
        if (release) source.textures.erase(entry);
        return 1;
    }

    static std::size_t VisitDefault(RenderManager& manager, bool release);
};

} // namespace Rml

namespace sharp {

using VisitRendererResources = std::size_t (*)(void*, Rml::RenderManager&, bool);

RMLUICORE_API bool retire_render_manager(Rml::RenderInterface* renderer, void* state, VisitRendererResources visit);

} // namespace sharp
