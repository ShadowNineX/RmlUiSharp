#include "drag_event_core.hpp"

namespace sharp {

Rml::Element* event_drag_source(const Rml::Event& event) noexcept {
    return DragEventScope::lookup(event);
}

} // namespace sharp
