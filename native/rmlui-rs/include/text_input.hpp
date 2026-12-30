#pragma once

#include "host.hpp"
#include <RmlUi/Core/TextInputContext.h>
#include <RmlUi/Core/TextInputHandler.h>
#include <stdexcept>
#include <string>
#include <unordered_map>
#include <utility>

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
        const int32_t default_binding;

        void notify(int64_t id, int action) {
            // Legacy bindings route by context name, or by the empty name for the startup handler.
            constexpr int runtime_default_flag = 4;
            owner.cb.text_input(name.c_str(), id, action | (default_binding > 1 ? runtime_default_flag : 0));
        }
    public:
        Handler(TextInputs& owner, Rml::String name, int32_t binding = 0)
            : owner(owner), name(std::move(name)), default_binding(binding) {}

        int32_t binding() const { return default_binding; }

        void OnActivate(Rml::TextInputContext* input) override {
            if (!input) return;
            auto [it, added] = owner.ids.try_emplace(input, owner.next_id);
            if (added) owner.live.emplace(owner.next_id++, input);
            notify(it->second, 0);
        }

        void OnDeactivate(Rml::TextInputContext* input) override {
            auto it = owner.ids.find(input);
            if (it != owner.ids.end()) notify(it->second, 1);
        }

        void OnDestroy(Rml::TextInputContext* input) override {
            auto it = owner.ids.find(input);
            if (it == owner.ids.end()) return;
            auto id = it->second;
            owner.ids.erase(it);
            owner.live.erase(id);
            notify(id, 2);
        }
    };

    Handler global{*this, "", 1};
    // RmlUi contexts and widget editors retain raw pointers to the handler selected at creation.
    std::unordered_map<int32_t, Handler> runtime_defaults;
    std::unordered_map<Rml::String, Handler> overrides;

public:
    explicit TextInputs(const Callbacks& cb) : cb(cb) {}
    void install() {
        if (cb.use_text_input) Rml::SetTextInputHandler(&global);
    }
    void set_default(int32_t binding) {
        Rml::TextInputHandler* handler = nullptr;
        if (binding > 1) {
            auto [it, added] = runtime_defaults.try_emplace(binding, *this, std::to_string(binding), binding);
            if (!added) throw std::invalid_argument("Text input handler binding already exists.");
            handler = &it->second;
        } else if (binding != 0) {
            throw std::invalid_argument("Invalid text input handler binding.");
        }
        Rml::SetTextInputHandler(handler);
    }
    static int32_t get_default_binding(const Rml::TextInputHandler* handler) {
        if (auto* managed = dynamic_cast<const Handler*>(handler)) return managed->binding();
        return 0;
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
