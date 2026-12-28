#pragma once

#include "event.hpp"
#include <RmlUi/Core/EventListener.h>
#include <RmlUi/Core/EventListenerInstancer.h>
#include <memory>
#include <unordered_map>

namespace sharp {

inline void detach_before_typed_inline_attribute(Rml::Element& element, const Rml::String& name, const Rml::Variant& value) {
    using V = Rml::Variant;
    if (name.size() <= 2 || name[0] != 'o' || name[1] != 'n' || value.GetType() == V::STRING || value.GetType() == V::NONE)
        return;
    // RmlUi detaches an existing inline listener for an empty variant, but not another native type.
    const auto* previous = element.GetAttribute(name);
    if (previous && previous->GetType() == V::STRING)
        element.RemoveAttribute(name);
}

struct InlineEventCallbacks {
    enum class Notification : int { Release, Attach, Detach };
    uint64_t (*create)(const char*, const char*, const char*);
    void (*notify)(uint64_t, Notification);
    int (*process)(uint64_t, const EventData*);
};

class ManagedInlineEventInstancer final : public Rml::EventListenerInstancer {
    const InlineEventCallbacks callbacks;

    class Listener final : public Rml::EventListener {
        ManagedInlineEventInstancer& owner;
        bool attached = false;

    public:
        uint64_t token = 0;
        explicit Listener(ManagedInlineEventInstancer& owner) : owner(owner) {}
        ~Listener() override {
            if (token) {
                using Notification = InlineEventCallbacks::Notification;
                owner.callbacks.notify(token, attached ? Notification::Detach : Notification::Release);
            }
        }
        void OnAttach(Rml::Element*) override {
            attached = true;
            owner.callbacks.notify(token, InlineEventCallbacks::Notification::Attach);
        }
        void OnDetach(Rml::Element*) override { owner.listeners.erase(this); }
        void ProcessEvent(Rml::Event& event) override {
            const int action = visit_event(event, [this](const EventData* data) { return owner.callbacks.process(token, data); });
            if (action == 1) event.StopPropagation();
            if (action == 2) event.StopImmediatePropagation();
        }
    };

    // RmlUi borrows each listener until OnDetach. Keep even a listener whose native attach fails
    // alive until shutdown, when any instance that never attached is released without OnDetach.
    std::unordered_map<Listener*, std::unique_ptr<Listener>> listeners;

public:
    explicit ManagedInlineEventInstancer(InlineEventCallbacks callbacks) : callbacks(callbacks) {}

    Rml::EventListener* InstanceEventListener(const Rml::String& value, Rml::Element* element) override {
        // SetAttributes stores the full dictionary before processing individual changes.
        const auto id = element->GetAttribute<Rml::String>("id", {});
        auto listener = std::make_unique<Listener>(*this);
        auto* instance = listener.get();
        listeners.emplace(instance, std::move(listener));
        instance->token = callbacks.create(value.c_str(), element->GetTagName().c_str(), id.c_str());
        if (instance->token) return instance;
        listeners.erase(instance);
        return nullptr;
    }
};

} // namespace sharp
