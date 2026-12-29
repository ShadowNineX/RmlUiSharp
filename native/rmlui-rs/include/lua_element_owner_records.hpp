#pragma once

#include "lua_data_model_session.hpp"
#include "lua_element_borrow_core.hpp"
#include <RmlUi/Core/Element.h>
#include <memory>
#include <unordered_map>
#include <utility>

namespace sharp_lua {

struct DirectElementDeleter {
    void operator()(Rml::Element* element) const noexcept {
        sharp::retire_lua_element(element);
        delete element;
    }
};

struct ElementOwnerRecord {
    lua_State* interpreter;
    bool movable;
    std::unique_ptr<Rml::Element, DirectElementDeleter> direct;
    Rml::ElementPtr owned;
    ElementOwnerRecord* next_released = nullptr;
};

// Only the original owning userdata is entered here. Aliases never prolong ownership.
inline std::unordered_map<void*, std::unique_ptr<ElementOwnerRecord>> element_owners;

class ElementOwnerDeferral;
inline ElementOwnerDeferral* active_element_call = nullptr;

class ElementOwnerDeferral {
    lua_State* const interpreter;
    ElementOwnerDeferral* const previous = active_element_call;
    ElementOwnerRecord* pending = nullptr;

public:
    explicit ElementOwnerDeferral(lua_State* active_interpreter) noexcept : interpreter(active_interpreter) {
        active_element_call = this;
    }

    ElementOwnerDeferral(const ElementOwnerDeferral&) = delete;
    ElementOwnerDeferral& operator=(const ElementOwnerDeferral&) = delete;

    ~ElementOwnerDeferral() noexcept {
        // Keep this frame active while destroying owners. Native destruction can
        // run callbacks that finalize more owners in the same interpreter.
        while (pending) {
            auto* released = pending;
            pending = released->next_released;
            delete released;
        }
        active_element_call = previous;
    }

    static void defer_if_active(lua_State* interpreter, std::unique_ptr<ElementOwnerRecord>& owner) noexcept {
        ElementOwnerDeferral* outermost = nullptr;
        for (auto* frame = active_element_call; frame; frame = frame->previous) {
            if (frame->interpreter == interpreter)
                outermost = frame;
        }
        if (outermost) {
            owner->next_released = outermost->pending;
            outermost->pending = owner.release();
        }
    }
};

inline int call_with_element_owners(lua_State* state, int argument_count) {
    // All function/argument stack preparation precedes this frame. Lua errors
    // return from the protected call before the owner queue is drained.
    auto* interpreter = active_data_model_interpreter(state);
    if (!interpreter) return luaL_error(state, "RmlUi Lua interpreter is no longer active");
    int status;
    {
        ElementOwnerDeferral deferred(interpreter);
        status = lua_pcall(state, argument_count, LUA_MULTRET, 0);
    }
    if (status != 0) return lua_error(state);
    return lua_gettop(state);
}

inline int call_protected_element_closure(lua_State* state) {
    const int argument_count = lua_gettop(state);
    lua_pushvalue(state, lua_upvalueindex(1));
    lua_insert(state, 1);
    return call_with_element_owners(state, argument_count);
}

inline void protect_element_closure(lua_State* state) {
    lua_pushcclosure(state, call_protected_element_closure, 1);
}

inline bool enroll_element_owner(void* key, lua_State* interpreter, bool movable) noexcept {
    if (!interpreter) return false;
    try {
        auto record = std::make_unique<ElementOwnerRecord>(ElementOwnerRecord{interpreter, movable, {}, {}});
        return element_owners.try_emplace(key, std::move(record)).second;
    } catch (...) {
        return false;
    }
}

inline ElementOwnerRecord* find_element_owner(void* key, lua_State* interpreter, bool movable) noexcept {
    if (!interpreter) return nullptr;
    const auto found = element_owners.find(key);
    if (found == element_owners.end() || found->second->interpreter != interpreter || found->second->movable != movable)
        return nullptr;
    return found->second.get();
}

inline void release_element_owner(lua_State* state, void* key) noexcept {
    auto* interpreter = active_data_model_interpreter(state);
    if (!interpreter) return;
    const auto found = element_owners.find(key);
    if (found == element_owners.end() || found->second->interpreter != interpreter)
        return;

    // Unlink first. A finalized userdata's address may be reused before the native call returns.
    auto released = element_owners.extract(found);
    ElementOwnerDeferral::defer_if_active(interpreter, released.mapped());
}

inline void shutdown_element_owners(lua_State* interpreter) noexcept {
    while (true) {
        auto found = element_owners.begin();
        while (found != element_owners.end() && found->second->interpreter != interpreter)
            ++found;
        if (found == element_owners.end())
            return;

        auto released = element_owners.extract(found);
    }
}

} // namespace sharp_lua
