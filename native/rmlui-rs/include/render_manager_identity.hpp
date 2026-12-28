#pragma once

#include "services.hpp"
#include <RmlUi/Core/Context.h>
#include <RmlUi/Core/Core.h>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/Texture.h>
#include <cstdint>
#include <limits>
#include <map>
#include <stdexcept>
#include <unordered_map>
#include <unordered_set>
#include <utility>

namespace sharp {

class RenderManagerIdentity {
    using SourceKey = std::pair<Rml::String, Rml::String>;
    struct Manager {
        int64_t id;
        std::map<SourceKey, Rml::TextureSource> textures;
        explicit Manager(int64_t id) : id(id) {}
    };

    std::unordered_map<Rml::RenderManager*, Manager> managers;
    int64_t next_id = 0;

public:
    int64_t remember(Rml::RenderManager& manager) {
        auto entry = managers.find(&manager);
        if (entry != managers.end()) return entry->second.id;
        if (next_id == (std::numeric_limits<int64_t>::max)())
            throw std::overflow_error("No render manager identities remain.");
        return managers.try_emplace(&manager, ++next_id).first->second.id;
    }

    Rml::Texture texture(System& system, Rml::RenderManager& manager, int64_t id,
                         const Rml::String& source, const Rml::String& definition_source) {
        const auto entry = managers.find(&manager);
        if (entry == managers.end() || entry->second.id != id)
            throw std::runtime_error("The render manager no longer belongs to this context.");
        auto& textures = entry->second.textures;
        auto texture = textures.try_emplace(SourceKey(source, definition_source), source, definition_source).first;
        // The synchronous file-source lookup must finish before caching a resolved path.
        // RmlUi's GetTexture and LoadTexture calls allow this checked join to unwind.
        const auto checked_join = system.check_path_join();
        return texture->second.GetTexture(manager);
    }

    void forget_unused() {
        std::unordered_set<Rml::RenderManager*> active;
        const int count = Rml::GetNumContexts();
        for (int i = 0; i < count; ++i)
            active.insert(&Rml::GetContext(i)->GetRenderManager());
        for (auto entry = managers.begin(); entry != managers.end();) {
            if (active.count(entry->first)) ++entry;
            else entry = managers.erase(entry);
        }
    }

    void clear() { managers.clear(); }
};

} // namespace sharp
