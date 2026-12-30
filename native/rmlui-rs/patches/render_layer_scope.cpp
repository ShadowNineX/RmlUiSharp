#include "render_layer_scope.hpp"
#include <algorithm>
#include <unordered_map>
#include <vector>

namespace sharp {
namespace {

struct LayerStack {
    std::vector<RenderLayerScope> layers;
    size_t depth = 0;
    bool declared = false;
};

thread_local std::unordered_map<const Rml::RenderManager*, LayerStack> render_layer_stacks;

} // namespace

void declare_layer_compositing(const Rml::RenderManager& manager, bool supported) noexcept {
    try { render_layer_stacks[&manager].declared = supported; }
    catch (...) {} // Unavailable metadata must not change native rendering.
}

bool supports_layer_compositing(const Rml::RenderManager& manager) noexcept {
    const auto found = render_layer_stacks.find(&manager);
    if (found == render_layer_stacks.end()) return false;
    const auto& stack = found->second;
    return stack.declared || std::any_of(stack.layers.begin(), stack.layers.end(),
        [](const RenderLayerScope& layer) { return layer.handle != 0; });
}

bool resolve_layer_scope(const Rml::RenderManager& manager, int depth, RenderLayerScope& scope) noexcept {
    if (depth < -1) return false;
    scope = {};
    if (depth == -1) return true;
    const auto found = render_layer_stacks.find(&manager);
    if (found == render_layer_stacks.end()) return false;
    const auto& stack = found->second;
    const auto offset = size_t(depth);
    if (offset == stack.depth) return true;
    if (offset > stack.depth || stack.layers.size() != stack.depth) return false;
    const auto& layer = stack.layers[stack.depth - offset - 1];
    // Zero from a native PushLayer is a failed push, distinct from the real base layer.
    // A renderer that recycles a still-live handle cannot identify either overlapping layer.
    if (!layer.handle || std::count_if(stack.layers.begin(), stack.layers.end(),
        [&](const RenderLayerScope& active) { return active.handle == layer.handle; }) != 1) return false;
    scope = layer;
    return true;
}

void record_layer_push(const Rml::RenderManager& manager, size_t depth, Rml::LayerHandle layer,
                       Rml::Rectanglei cleared_region) noexcept {
    try {
        auto& stack = render_layer_stacks[&manager];
        stack.depth = depth;
        // An allocation failure leaves a gap. Resume tracking only after it has been popped.
        if (stack.layers.size() == depth - 1) stack.layers.push_back({layer, cleared_region});
    } catch (...) {} // The native stack still owns and balances the actual renderer handles.
}

void record_layer_pop(const Rml::RenderManager& manager, size_t depth) noexcept {
    const auto found = render_layer_stacks.find(&manager);
    if (found == render_layer_stacks.end()) return;
    auto& stack = found->second;
    stack.depth = depth;
    if (stack.layers.size() > depth) stack.layers.pop_back();
    // Keep room for ordinary nesting and release unusually large stacks at the base.
    if (depth == 0 && stack.layers.capacity() > 16) std::vector<RenderLayerScope>().swap(stack.layers);
}

void forget_layer_stack(const Rml::RenderManager& manager) noexcept {
    render_layer_stacks.erase(&manager);
}

} // namespace sharp
