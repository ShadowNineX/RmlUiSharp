#pragma once

#include "host.hpp"
#include <RmlUi/Core/TextInputContext.h>
#include <RmlUi/Core/TextInputHandler.h>
#include <stdexcept>
#include <unordered_map>

namespace sharp {

// WidgetTextInputContext lives until its element is destroyed, even across blur and refocus.
// Only session-local IDs pass to the managed callbacks.
class TextInputs {
    const Callbacks& cb;
    int64_t next_id = 1;
    std::unordered_map<Rml::TextInputContext*, int64_t> ids;
    std::unordered_map<int64_t, Rml::TextInputContext*> live;

    class Handler final : public Rml::TextInputHandler {
        TextInputs& owner;
        const Rml::String name;
    public:
        Handler(TextInputs& owner, const Rml::String& name) : owner(owner), name(name) {}

        void OnActivate(Rml::TextInputContext* input) override {
            if (!input) return;
            auto [it, added] = owner.ids.try_emplace(input, owner.next_id);
            if (added) owner.live.emplace(owner.next_id++, input);
            owner.cb.text_input(name.c_str(), it->second, 0);
        }

        void OnDeactivate(Rml::TextInputContext* input) override {
            auto it = owner.ids.find(input);
            if (it != owner.ids.end()) owner.cb.text_input(name.c_str(), it->second, 1);
        }

        void OnDestroy(Rml::TextInputContext* input) override {
            auto it = owner.ids.find(input);
            if (it == owner.ids.end()) return;
            auto id = it->second;
            owner.ids.erase(it);
            owner.live.erase(id);
            owner.cb.text_input(name.c_str(), id, 2);
        }
    };

    Handler global{*this, ""};
    std::unordered_map<Rml::String, Handler> overrides;

public:
    explicit TextInputs(const Callbacks& cb) : cb(cb) {}
    void install() {
        if (cb.use_text_input) Rml::SetTextInputHandler(&global);
    }
    void create(const Rml::String& name, Rml::Vector2i dimensions, Rml::RenderInterface* renderer, bool custom) {
        Rml::TextInputHandler* handler = nullptr;
        if (custom) {
            auto [it, added] = overrides.try_emplace(name, *this, name);
            if (!added) throw std::runtime_error("Context already exists: " + name);
            handler = &it->second;
        }
        try {
            if (!Rml::CreateContext(name, dimensions, renderer, handler))
                throw std::runtime_error("Could not create context: " + name);
        } catch (...) {
            if (custom) overrides.erase(name);
            throw;
        }
    }
    // Called after the context and its detached element trees have been released.
    void remove(const Rml::String& name) { overrides.erase(name); }
    Rml::TextInputContext& get(int64_t id) {
        auto it = live.find(id);
        if (it == live.end()) throw std::runtime_error("The text input no longer exists.");
        return *it->second;
    }
};
} // namespace sharp
