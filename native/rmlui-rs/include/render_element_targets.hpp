#pragma once

#include <RmlUi/Core/Element.h>
#include <cstdint>

namespace sharp {

struct RenderElementTargets {
    void* state;
    void (*visit)(void*, Rml::Element*) noexcept;
    Rml::Element* (*resolve)(void*, int64_t) noexcept;
};

// Only installed for one synchronous Context::Render call.
RMLUICORE_API const RenderElementTargets* set_render_element_targets(const RenderElementTargets* targets) noexcept;
RMLUICORE_API Rml::Element* find_rendered_element(int64_t id) noexcept;
void record_rendered_element(Rml::Element* element) noexcept;

} // namespace sharp
