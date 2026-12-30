#include "render_element_targets.hpp"
#include <utility>

namespace sharp {
namespace {

thread_local const RenderElementTargets* active_targets = nullptr;

} // namespace

const RenderElementTargets* set_render_element_targets(const RenderElementTargets* targets) noexcept {
    return std::exchange(active_targets, targets);
}

Rml::Element* find_rendered_element(int64_t id) noexcept {
    return active_targets ? active_targets->resolve(active_targets->state, id) : nullptr;
}

void record_rendered_element(Rml::Element* element) noexcept {
    if (active_targets) active_targets->visit(active_targets->state, element);
}

} // namespace sharp
