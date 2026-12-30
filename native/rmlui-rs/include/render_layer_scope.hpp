#pragma once

#include <RmlUi/Core/RenderManager.h>

namespace sharp {

struct RenderLayerScope {
    Rml::LayerHandle handle = {};
    Rml::Rectanglei cleared_region = Rml::Rectanglei::MakeInvalid();
};

// The engine annotates capability declarations, while RenderManager tracks actual layer
// pushes for every renderer on the session thread. No recorded layer survives its pop.
RMLUICORE_API void declare_layer_compositing(const Rml::RenderManager& manager, bool supported) noexcept;
RMLUICORE_API bool supports_layer_compositing(const Rml::RenderManager& manager) noexcept;
RMLUICORE_API bool resolve_layer_scope(const Rml::RenderManager& manager, int depth, RenderLayerScope& scope) noexcept;

// Used only inside the guarded native core.
void record_layer_push(const Rml::RenderManager& manager, size_t depth, Rml::LayerHandle layer,
    Rml::Rectanglei cleared_region) noexcept;
void record_layer_pop(const Rml::RenderManager& manager, size_t depth) noexcept;
void forget_layer_stack(const Rml::RenderManager& manager) noexcept;

} // namespace sharp
