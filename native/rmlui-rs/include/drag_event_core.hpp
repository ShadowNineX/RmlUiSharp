#pragma once

#include <RmlUi/Core/Element.h>
#include <RmlUi/Core/Event.h>

namespace sharp {

// Stack records used by guarded Core translation units only. Parameter dictionaries
// can be reused for several events, and nested synthetic events have their own dictionaries.
// Check the context's current drag slot as well as liveness after callbacks, because
// detaching an element can cancel its drag while the element is still alive.
class DragParameterScope {
    inline static thread_local DragParameterScope* active = nullptr;
    DragParameterScope* previous;
    const Rml::Dictionary& parameters;
    Rml::Element* const& current_source;
    Rml::ObserverPtr<Rml::Element> source;
    bool replaced = false;

    static const DragParameterScope* find(const Rml::Dictionary& parameters) noexcept {
        for (auto* scope = active; scope; scope = scope->previous)
            if (&scope->parameters == &parameters) return scope;
        return nullptr;
    }

public:
    DragParameterScope(const Rml::Dictionary& parameters, Rml::Element*& element)
        : previous(active), parameters(parameters), current_source(element),
          source(element ? element->GetObserverPtr() : nullptr) { active = this; }
    ~DragParameterScope() { active = previous; }
    DragParameterScope(const DragParameterScope&) = delete;
    DragParameterScope& operator=(const DragParameterScope&) = delete;

    bool was_replaced() const noexcept { return replaced; }
    bool has_current_source() const noexcept { return !replaced && current_source && source.get() == current_source; }

    static void replace_gesture(Rml::Element*& current_source) noexcept {
        // A nested primary press can select the same element while an older event is on the stack.
        for (auto* scope = active; scope; scope = scope->previous)
            if (&scope->current_source == &current_source) scope->replaced = true;
    }

    static bool permits_dispatch(const Rml::Dictionary& parameters) noexcept {
        const auto* scope = find(parameters);
        return !scope || scope->has_current_source();
    }

    static Rml::ObserverPtr<Rml::Element> lookup(const Rml::Dictionary& parameters) noexcept {
        const auto* scope = find(parameters);
        return scope ? scope->source : nullptr;
    }
};

class DragEventScope {
    inline static thread_local const DragEventScope* active = nullptr;
    const DragEventScope* previous;
    const Rml::Event& event;
    Rml::ObserverPtr<Rml::Element> source;

public:
    DragEventScope(const Rml::Event& event, Rml::ObserverPtr<Rml::Element> source) noexcept
        : previous(active), event(event), source(std::move(source)) {
        if (this->source) active = this;
    }
    ~DragEventScope() {
        if (active == this) active = previous;
    }
    DragEventScope(const DragEventScope&) = delete;
    DragEventScope& operator=(const DragEventScope&) = delete;

    static Rml::Element* lookup(const Rml::Event& event) noexcept {
        for (auto* scope = active; scope; scope = scope->previous)
            if (&scope->event == &event) return scope->source.get();
        return nullptr;
    }
};

RMLUICORE_API Rml::Element* event_drag_source(const Rml::Event& event) noexcept;

} // namespace sharp
