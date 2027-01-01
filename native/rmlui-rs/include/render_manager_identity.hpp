#pragma once

#include "services.hpp"
#include "filter_parameters.hpp"
#include <RmlUi/Core/CallbackTexture.h>
#include <RmlUi/Core/CompiledFilterShader.h>
#include <RmlUi/Core/Context.h>
#include <RmlUi/Core/Core.h>
#include <RmlUi/Core/Geometry.h>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/Texture.h>
#include <cstdint>
#include <limits>
#include <map>
#include <memory>
#include <stdexcept>
#include <type_traits>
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
        std::unordered_map<int64_t, Rml::CompiledFilter> compiled_filters;
        std::unordered_map<int64_t, Rml::CompiledShader> compiled_shaders;
        std::unordered_map<int64_t, Rml::Geometry> geometries;
        explicit Manager(int64_t id) : id(id) {}
    };

    std::unordered_map<Rml::RenderManager*, Manager> managers;
    int64_t next_id = 0;
    int64_t next_texture_id = 0;
    int64_t next_filter_id = 0;
    int64_t next_shader_id = 0;
    int64_t next_geometry_id = 0;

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
    using GenerateWithContext = uintptr_t (*)(void*, int32_t, int32_t, int32_t*, int32_t*);
    using Drop = void (*)(void*);
    int64_t remember(Rml::RenderManager& manager) {
        auto entry = managers.find(&manager);
        if (entry != managers.end()) return entry->second.id;
        if (next_id == (std::numeric_limits<int64_t>::max)())
            throw std::overflow_error("No render manager identities remain.");
        return managers.try_emplace(&manager, ++next_id).first->second.id;
    }

    Rml::Vector2i viewport(Rml::RenderManager& manager, int64_t id) {
        require_manager(manager, id);
        return manager.GetViewport();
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

    template <typename Generator>
    int64_t make_factory_texture(Rml::RenderManager& manager, Rml::RenderInterface& backend, int64_t id, void* state,
                                 Generator generate, Drop drop, int32_t& accepted) {
        if (!state || !generate || !drop)
            throw std::invalid_argument("Invalid callback texture factory.");
        // shared_ptr calls the deleter even if it cannot allocate its control block.
        accepted = 1;
        std::shared_ptr<void> owner(state, drop);
        return make_texture(manager, id, [owner = std::move(owner), generate, &backend](const Rml::CallbackTextureInterface& texture) {
            Rml::Vector2i dimensions(0, 0);
            uintptr_t handle;
            if constexpr (std::is_same_v<Generator, GenerateWithContext>) {
                const auto viewport = texture.GetRenderManager().GetViewport();
                handle = generate(owner.get(), viewport.x, viewport.y, &dimensions.x, &dimensions.y);
            } else {
                handle = generate(owner.get(), &dimensions.x, &dimensions.y);
            }
            if (handle) {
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

    int64_t capture_layer_texture(Rml::RenderManager& manager, int64_t id, Rml::LayerHandle layer,
                                  Rml::Rectanglei entry_scissor) {
        require_manager(manager, id);
        if (!layer || manager.GetTopLayer() != layer) return 0;
        const auto region = manager.GetScissorRegion();
        // PushLayer only guarantees the new layer was cleared inside the incoming scissor.
        const auto viewport = Rml::Rectanglei::FromSize(manager.GetViewport());
        const auto cleared = viewport.IntersectIfValid(entry_scissor);
        if (!region.Valid() || region.Right() <= region.Left() || region.Bottom() <= region.Top() ||
            region.Left() < cleared.Left() || region.Top() < cleared.Top() ||
            region.Right() > cleared.Right() || region.Bottom() > cleared.Bottom())
            return 0;

        const auto texture_id = make_texture(manager, id, [captured = false](const Rml::CallbackTextureInterface& texture) mutable {
            // A GPU snapshot belongs to this layer and draw. A texture eviction cannot recreate it.
            if (std::exchange(captured, true)) return false;
            texture.SaveLayerAsTexture();
            return true;
        });
        try {
            // Callback textures generate on demand. Force capture now, while this layer is still active.
            const auto size = callback_texture_dimensions(manager, id, texture_id);
            if (size.x > 0 && size.y > 0) return texture_id;
        } catch (...) {
            release_callback_texture(id, texture_id);
            throw;
        }
        release_callback_texture(id, texture_id);
        return 0;
    }

    Rml::Texture find_callback_texture(Rml::RenderManager& manager, int64_t id, int64_t texture_id) const {
        const auto entry = managers.find(&manager);
        if (entry == managers.end() || entry->second.id != id) return {};
        const auto& owned = entry->second.callback_textures;
        const auto texture = owned.find(texture_id);
        return texture == owned.end() ? Rml::Texture{} : Rml::Texture(texture->second);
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

    int64_t compile_filter(Rml::RenderManager& manager, int64_t id, const Rml::String& name, const Rml::Dictionary& values) {
        auto& filters = require_manager(manager, id).compiled_filters;
        if (!valid_named_builtin_filter(name, values))
            throw std::invalid_argument("Invalid built-in filter parameters.");
        if (next_filter_id == (std::numeric_limits<int64_t>::max)())
            throw std::overflow_error("No compiled filter identities remain.");
        auto filter = manager.CompileFilter(name, values);
        if (!filter) return 0;
        const auto filter_id = ++next_filter_id;
        filters.emplace(filter_id, std::move(filter));
        return filter_id;
    }

    void release_compiled_filter(int64_t manager_id, int64_t filter_id) {
        for (auto& pair : managers) {
            if (pair.second.id == manager_id) {
                auto owned = pair.second.compiled_filters.extract(filter_id);
                return;
            }
        }
    }

    bool append_filter_handles(Rml::RenderManager& manager, const int64_t* ids, size_t count, Rml::FilterHandleList& handles) {
        if (count == 0) return true;
        const auto entry = managers.find(&manager);
        if (entry == managers.end()) return false;
        auto& filters = entry->second.compiled_filters;
        handles.reserve(count);
        for (size_t i = 0; i < count; ++i) {
            auto filter = filters.find(ids[i]);
            if (filter == filters.end()) return false;
            filter->second.AddHandleTo(handles);
        }
        return handles.size() == count;
    }

    int64_t compile_shader(Rml::RenderManager& manager, int64_t id, const Rml::String& name, const Rml::Dictionary& values) {
        auto& shaders = require_manager(manager, id).compiled_shaders;
        ShaderProjection projected;
        if (!projected.read_direct(name, values))
            throw std::invalid_argument("Invalid built-in shader parameters.");
        if (next_shader_id == (std::numeric_limits<int64_t>::max)())
            throw std::overflow_error("No compiled shader identities remain.");
        auto shader = manager.CompileShader(name, values);
        if (!shader) return 0;
        const auto shader_id = ++next_shader_id;
        shaders.emplace(shader_id, std::move(shader));
        return shader_id;
    }

    void release_compiled_shader(int64_t manager_id, int64_t shader_id) {
        for (auto& pair : managers) {
            if (pair.second.id == manager_id) {
                auto owned = pair.second.compiled_shaders.extract(shader_id);
                return;
            }
        }
    }

    const Rml::CompiledShader* find_shader(Rml::RenderManager& manager, int64_t id) const {
        const auto entry = managers.find(&manager);
        if (entry == managers.end()) return nullptr;
        const auto found = entry->second.compiled_shaders.find(id);
        return found == entry->second.compiled_shaders.end() ? nullptr : &found->second;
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

    void forget(Rml::RenderManager& manager) { managers.erase(&manager); }

    int64_t make_geometry(Rml::RenderManager& manager, int64_t id, Rml::Mesh mesh) {
        auto& geometries = require_manager(manager, id).geometries;
        if (next_geometry_id == (std::numeric_limits<int64_t>::max)())
            throw std::overflow_error("No native geometry identities remain.");
        auto geometry = manager.MakeGeometry(std::move(mesh));
        if (!geometry) throw std::runtime_error("RmlUi rejected the mesh.");
        const auto geometry_id = ++next_geometry_id;
        geometries.emplace(geometry_id, std::move(geometry));
        return geometry_id;
    }

    void replace_geometry(int64_t manager_id, int64_t geometry_id, Rml::Mesh mesh) {
        for (auto& [manager, entry] : managers) {
            if (entry.id != manager_id) continue;
            auto& current = entry.geometries.at(geometry_id);
            auto replacement = manager->MakeGeometry(std::move(mesh));
            if (!replacement) throw std::runtime_error("RmlUi rejected the replacement mesh.");
            // Publish the replacement before releasing the old renderer resource.
            std::swap(current, replacement);
            return;
        }
        throw std::invalid_argument("The geometry's render manager is no longer available.");
    }

    void release_geometry(int64_t manager_id, int64_t geometry_id) {
        for (auto& pair : managers) {
            if (pair.second.id == manager_id) {
                auto owned = pair.second.geometries.extract(geometry_id);
                return;
            }
        }
    }

    Rml::Geometry* find_geometry(Rml::RenderManager& manager, int64_t manager_id, int64_t geometry_id) {
        const auto entry = managers.find(&manager);
        if (entry == managers.end() || entry->second.id != manager_id) return nullptr;
        const auto found = entry->second.geometries.find(geometry_id);
        return found == entry->second.geometries.end() ? nullptr : &found->second;
    }

    void clear() { managers.clear(); }
};

} // namespace sharp
