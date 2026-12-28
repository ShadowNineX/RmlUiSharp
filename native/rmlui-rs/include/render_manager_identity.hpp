#pragma once

#include "services.hpp"
#include <RmlUi/Core/CallbackTexture.h>
#include <RmlUi/Core/Context.h>
#include <RmlUi/Core/Core.h>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/Texture.h>
#include <cstdint>
#include <limits>
#include <map>
#include <memory>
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
        std::unordered_map<int64_t, Rml::CallbackTexture> callback_textures;
        explicit Manager(int64_t id) : id(id) {}
    };

    std::unordered_map<Rml::RenderManager*, Manager> managers;
    int64_t next_id = 0;
    int64_t next_texture_id = 0;

    Manager& require_manager(Rml::RenderManager& manager, int64_t id) {
        const auto entry = managers.find(&manager);
        if (entry == managers.end() || entry->second.id != id)
            throw std::runtime_error("The render manager no longer belongs to this context.");
        return entry->second;
    }

    int64_t make_texture(Rml::RenderManager& manager, int64_t id, Rml::CallbackTextureFunction callback) {
        auto& textures = require_manager(manager, id).callback_textures;
        if (next_texture_id == (std::numeric_limits<int64_t>::max)())
            throw std::overflow_error("No callback texture identities remain.");
        const auto texture_id = ++next_texture_id;
        textures.emplace(texture_id, manager.MakeCallbackTexture(std::move(callback)));
        return texture_id;
    }

public:
    using Generate = uintptr_t (*)(void*, int32_t*, int32_t*);
    using Drop = void (*)(void*);
    int64_t remember(Rml::RenderManager& manager) {
        auto entry = managers.find(&manager);
        if (entry != managers.end()) return entry->second.id;
        if (next_id == (std::numeric_limits<int64_t>::max)())
            throw std::overflow_error("No render manager identities remain.");
        return managers.try_emplace(&manager, ++next_id).first->second.id;
    }

    Rml::Texture texture(System& system, Rml::RenderManager& manager, int64_t id,
                         const Rml::String& source, const Rml::String& definition_source) {
        auto& textures = require_manager(manager, id).textures;
        auto texture = textures.try_emplace(SourceKey(source, definition_source), source, definition_source).first;
        // The synchronous file-source lookup must finish before caching a resolved path.
        // RmlUi's GetTexture and LoadTexture calls allow this checked join to unwind.
        const auto checked_join = system.check_path_join();
        return texture->second.GetTexture(manager);
    }

    int64_t make_pixel_texture(Rml::RenderManager& manager, int64_t id, const uint8_t* pixels,
                               size_t length, int32_t width, int32_t height) {
        if (width <= 0 || height <= 0 || length % 4 != 0 ||
            uint64_t(width) * uint64_t(height) != length / 4)
            throw std::invalid_argument("Invalid callback texture dimensions.");

        auto data = Rml::MakeShared<Rml::Vector<Rml::byte>>(pixels, pixels + length);
        return make_texture(manager, id, [data = std::move(data), size = Rml::Vector2i(width, height)](
            const Rml::CallbackTextureInterface& texture) {
            texture.GenerateTexture({data->data(), data->size()}, size);
            // A zero handle is retryable. False would permanently mark this upstream entry failed.
            return true;
        });
    }

    int64_t make_factory_texture(Rml::RenderManager& manager, Rml::RenderInterface& backend, int64_t id, void* state,
                                 Generate generate, Drop drop, int32_t& accepted) {
        if (!state || !generate || !drop)
            throw std::invalid_argument("Invalid callback texture factory.");
        // shared_ptr calls the deleter even if it cannot allocate its control block.
        accepted = 1;
        std::shared_ptr<void> owner(state, drop);
        return make_texture(manager, id, [owner = std::move(owner), generate, &backend](const Rml::CallbackTextureInterface& texture) {
            Rml::Vector2i dimensions(0, 0);
            if (const auto handle = generate(owner.get(), &dimensions.x, &dimensions.y)) {
                if (dimensions.x > 0 && dimensions.y > 0)
                    texture.SetTextureHandle(handle, dimensions);
                else
                    backend.ReleaseTexture(handle);
            }
            return true;
        });
    }

    Rml::Vector2i callback_texture_dimensions(Rml::RenderManager& manager, int64_t id, int64_t texture_id) {
        const auto& owned = require_manager(manager, id).callback_textures.at(texture_id);
        return Rml::Texture(owned).GetDimensions();
    }

    void release_callback_texture(int64_t manager_id, int64_t texture_id) {
        for (auto& pair : managers) {
            if (pair.second.id == manager_id) {
                // Unlink before destroying the native resource and dropping its managed factory.
                auto owned = pair.second.callback_textures.extract(texture_id);
                return;
            }
        }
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
