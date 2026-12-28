#pragma once

#include "event.hpp"
#include <RmlUi/Core/Context.h>
#include <RmlUi/Core/ContextInstancer.h>
#include <RmlUi/Core/EventInstancer.h>
#include <memory>
#include <unordered_map>
#include <utility>

namespace sharp {

using ReleaseManagedInstance = void (*)(uint64_t);

// Factory assigns its native releaser after our Instance method returns. Ordinary unique_ptr
// owns the canonical object on exception paths before that handoff.
template <typename T>
class ManagedObjectLifetimes {
    ReleaseManagedInstance callback;
    std::unordered_map<T*, uint64_t> instances;

public:
    explicit ManagedObjectLifetimes(ReleaseManagedInstance callback) : callback(callback) {}

    template <typename... Args>
    T* create(uint64_t token, Args&&... args) {
        try {
            auto instance = std::make_unique<T>(std::forward<Args>(args)...);
            if (token) instances.emplace(instance.get(), token);
            return instance.release();
        } catch (...) {
            if (token) callback(token);
            throw;
        }
    }

    void release(T* instance) {
        uint64_t token = 0;
        const auto found = instances.find(instance);
        if (found != instances.end()) {
            token = found->second;
            instances.erase(found);
        }
        delete instance;
        if (token) callback(token);
    }
};

class ManagedContextInstancer final : public Rml::ContextInstancer {
public:
    using CreateCallback = int (*)(const char*, int, uint64_t*);

    ManagedContextInstancer(CreateCallback create, ReleaseManagedInstance release)
        : create_callback(create), lifetimes(release) {}

    Rml::ContextPtr InstanceContext(const Rml::String& name, Rml::RenderManager* renderer, Rml::TextInputHandler* input) override {
        uint64_t token = 0;
        if (!create_callback(name.c_str(), input != nullptr, &token)) return {};
        return Rml::ContextPtr(lifetimes.create(token, name, renderer, input));
    }

    void ReleaseContext(Rml::Context* context) override { lifetimes.release(context); }
    void Release() override {} // Engine owns this instancer until Factory shutdown.

private:
    CreateCallback create_callback;
    ManagedObjectLifetimes<Rml::Context> lifetimes;
};

struct EventInstanceData {
    const char* type;
    const char* target_id;
    const char* target_tag;
    const VariantData* parameters;
    size_t count;
    int id, interruptible, custom;
};

class ManagedEventInstancer final : public Rml::EventInstancer {
public:
    using InsertOverride = int (*)(void*, const VariantData*);
    using CreateCallback = int (*)(const EventInstanceData*, void*, InsertOverride, uint64_t*);

    ManagedEventInstancer(CreateCallback create, ReleaseManagedInstance release)
        : create_callback(create), lifetimes(release), release_callback(release) {}

    Rml::EventPtr InstanceEvent(Rml::Element* target, Rml::EventId id, const Rml::String& type,
        const Rml::Dictionary& parameters, bool interruptible) override {
        const auto values = named_values(parameters);
        const bool custom = id >= Rml::EventId::FirstCustomId;
        const EventInstanceData data{ type.c_str(), target ? target->GetId().c_str() : "", target ? target->GetTagName().c_str() : "",
            values.data(), values.size(), int(id), interruptible, custom };
        uint64_t token = 0;
        Rml::Dictionary updates;
        if (!create_callback(&data, custom ? &updates : nullptr, insert_override, &token) || updates.empty())
            return Rml::EventPtr(lifetimes.create(token, target, id, type, parameters, interruptible));

        Rml::Dictionary merged;
        try {
            merged = parameters;
            for (auto& pair : updates) merged[pair.first] = std::move(pair.second);
        } catch (...) {
            if (token) release_callback(token);
            throw;
        }
        return Rml::EventPtr(lifetimes.create(token, target, id, type, merged, interruptible));
    }

    void ReleaseEvent(Rml::Event* event) override { lifetimes.release(event); }
    void Release() override {} // Engine owns this instancer until Factory shutdown.

private:
    static int insert_override(void* destination, const VariantData* data) noexcept {
        if (!destination || !data || !data->name) return 0;
        try {
            const Rml::String name(data->name);
            if (name == "mouse_x" || name == "mouse_y") return 0;
            Rml::Variant value;
            if (!VariantData::assign(&value, data)) return 0;
            (*static_cast<Rml::Dictionary*>(destination))[name] = std::move(value);
            return 1;
        } catch (...) { return 0; }
    }

    CreateCallback create_callback;
    ManagedObjectLifetimes<Rml::Event> lifetimes;
    ReleaseManagedInstance release_callback;
};

} // namespace sharp
