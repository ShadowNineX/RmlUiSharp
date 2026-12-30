#pragma once

#include "variant_lists.hpp"
#include <RmlUi/Core/Element.h>
#include <RmlUi/Core/Event.h>
#include <RmlUi/Core/Variant.h>
#include <cstdint>
#include <vector>

namespace sharp {

// Borrowed for the duration of a callback. No RmlUi object pointer crosses into a managed value.
struct VariantData {
    const char* name = nullptr;
    const char* text = nullptr;
    uint64_t integer = 0;
    double number = 0;
    float x = 0, y = 0, z = 0, w = 0;
    int type = Rml::Variant::NONE;
    const void* items = nullptr;
    size_t item_count = 0;
    // On reads, items identifies native list storage and copy_items writes explicit wire elements.
    // On writes, items points directly to the wire elements and copy_items is null.
    int (*copy_items)(const void*, void*, size_t) noexcept = nullptr;

    template<typename Wire, typename List>
    void borrow_list(const List& list) noexcept {
        items = &list;
        item_count = list.size();
        copy_items = &copy_variant_items<Wire, List>;
    }

    static VariantData from(const Rml::Variant& v, const char* name) {
        VariantData p;
        p.name = name;
        p.type = int(v.GetType());
        using V = Rml::Variant;
        switch (v.GetType()) {
        case V::BOOL: p.integer = v.GetReference<bool>(); break;
        case V::BYTE: p.integer = v.GetReference<Rml::byte>(); break;
        case V::CHAR: p.integer = static_cast<unsigned char>(v.GetReference<char>()); break;
        case V::INT: p.integer = uint64_t(v.GetReference<int>()); break;
        case V::INT64: p.integer = uint64_t(v.GetReference<int64_t>()); break;
        case V::UINT: p.integer = v.GetReference<unsigned>(); break;
        case V::UINT64: p.integer = v.GetReference<uint64_t>(); break;
        case V::FLOAT: p.number = v.GetReference<float>(); break;
        case V::DOUBLE: p.number = v.GetReference<double>(); break;
        case V::STRING: p.text = v.GetReference<Rml::String>().c_str(); break;
        case V::VECTOR2: { auto a = v.GetReference<Rml::Vector2f>(); p.x = a.x; p.y = a.y; break; }
        case V::VECTOR3: { auto a = v.GetReference<Rml::Vector3f>(); p.x = a.x; p.y = a.y; p.z = a.z; break; }
        case V::VECTOR4: { auto a = v.GetReference<Rml::Vector4f>(); p.x = a.x; p.y = a.y; p.z = a.z; p.w = a.w; break; }
        case V::COLOURB: { auto c = v.GetReference<Rml::Colourb>(); p.x = c.red; p.y = c.green; p.z = c.blue; p.w = c.alpha; break; }
        case V::COLOURF: { auto c = v.GetReference<Rml::Colourf>(); p.x = c.red; p.y = c.green; p.z = c.blue; p.w = c.alpha; break; }
        case V::TRANSITIONLIST: {
            const auto& transition = v.GetReference<Rml::TransitionList>();
            p.integer = transition.none ? 0u : (transition.all ? 1u : 2u);
            p.borrow_list<VariantTransitionSnapshot>(transition.transitions);
            break;
        }
        case V::ANIMATIONLIST: {
            const auto& animations = v.GetReference<Rml::AnimationList>();
            p.items = &animations;
            p.item_count = animations.size();
            p.copy_items = &visit_variant_animations;
            break;
        }
        case V::COLORSTOPLIST: p.borrow_list<VariantColorStop>(v.GetReference<Rml::ColorStopList>()); break;
        case V::BOXSHADOWLIST: p.borrow_list<VariantBoxShadow>(v.GetReference<Rml::BoxShadowList>()); break;
        default: break; // Opaque pointers and engine-owned objects remain native.
        }
        return p;
    }

    static int insert(void* destination, const VariantData* p) noexcept {
        if (!destination || !p || !p->name) return 0;
        try {
            auto& out = (*static_cast<Rml::Dictionary*>(destination))[p->name];
            return assign(&out, p);
        } catch (...) { return 0; }
    }

    static int assign(void* destination, const VariantData* p) noexcept {
        if (!destination || !p) return 0;
        try {
            auto& out = *static_cast<Rml::Variant*>(destination);
            using V = Rml::Variant;
            switch (p->type) {
            case V::NONE: break;
            case V::BOOL: out = p->integer != 0; break;
            case V::BYTE: out = Rml::byte(p->integer); break;
            case V::CHAR: out = char(p->integer); break;
            case V::INT: out = int(p->integer); break;
            case V::INT64: out = int64_t(p->integer); break;
            case V::UINT: out = unsigned(p->integer); break;
            case V::UINT64: out = p->integer; break;
            case V::FLOAT: out = float(p->number); break;
            case V::DOUBLE: out = p->number; break;
            case V::STRING: out = Rml::String(p->text ? p->text : ""); break;
            case V::VECTOR2: out = Rml::Vector2f(p->x, p->y); break;
            case V::VECTOR3: out = Rml::Vector3f(p->x, p->y, p->z); break;
            case V::VECTOR4: out = Rml::Vector4f(p->x, p->y, p->z, p->w); break;
            case V::COLOURB: out = Rml::Colourb(Rml::byte(p->x), Rml::byte(p->y), Rml::byte(p->z), Rml::byte(p->w)); break;
            case V::COLOURF: out = Rml::Colourf(p->x, p->y, p->z, p->w); break;
            case V::COLORSTOPLIST:
                return p->copy_items ? 0 : assign_variant_items<VariantColorStop, Rml::ColorStopList>(out, p->items, p->item_count);
            case V::BOXSHADOWLIST:
                return p->copy_items ? 0 : assign_variant_items<VariantBoxShadow, Rml::BoxShadowList>(out, p->items, p->item_count);
            default: return 0;
            }
            return 1;
        } catch (...) { return 0; }
    }
};

inline std::vector<VariantData> named_values(const Rml::Dictionary& values) {
    std::vector<VariantData> result;
    result.reserve(values.size());
    for (const auto& pair : values)
        result.push_back(VariantData::from(pair.second, pair.first.c_str()));
    return result;
}

// Valid only during the listener callback. These readers do not dispatch or modify the DOM.
struct EventEndpointView {
    using ParentReader = int (*)(const void*, const Rml::Element*, EventEndpointView*, const char**) noexcept;

    int64_t handle = 0;
    const char* tag = nullptr;
    int focus = 0;
    const Rml::Element* element = nullptr;
    int (*has_class)(const Rml::Element*, const char*, int) noexcept = nullptr;
    int (*read_attribute)(const Rml::Element*, const char*, VariantData*) noexcept = nullptr;
    const void* reader_state = nullptr;
    ParentReader read_parent = nullptr;

    static EventEndpointView from(const Rml::Element* element, int64_t handle,
                                  const void* reader_state, ParentReader read_parent) {
        if (!element) return {};
        return {handle, element->GetTagName().c_str(), element->IsPseudoClassSet("focus"),
                element, &HasClass, &ReadAttribute, reader_state, read_parent};
    }

private:
    static int HasClass(const Rml::Element* element, const char* name, int pseudo) noexcept {
        try {
            return pseudo ? element->IsPseudoClassSet(name) : element->IsClassSet(name);
        } catch (...) { return -1; }
    }

    static int ReadAttribute(const Rml::Element* element, const char* name, VariantData* result) noexcept {
        try {
            const auto* attribute = element->GetAttribute(name);
            if (!attribute) return 0;
            *result = VariantData::from(*attribute, nullptr);
            return 1;
        } catch (...) { return -1; }
    }
};

struct EventData {
    const char* type;
    const char* target;
    const char* current;
    const char* value;
    const VariantData* parameters;
    size_t count;
    int id, phase, interruptible, propagating, immediate;
    float x, y;
    EventEndpointView target_endpoint, current_endpoint;
    struct DragSource {
        int64_t handle = 0;
        const char* id = nullptr;
        const char* tag = nullptr;
    } drag_source;
};

inline std::vector<VariantData> data_arguments(const Rml::VariantList& arguments) {
    std::vector<VariantData> result;
    result.reserve(arguments.size());
    for (const auto& value : arguments) result.push_back(VariantData::from(value, nullptr));
    return result;
}

template<typename Callback>
inline int visit_event(Rml::Event& e, Callback callback, EventEndpointView target_endpoint = {},
                       EventEndpointView current_endpoint = {}, EventData::DragSource drag_source = {}) {
    const auto value = e.GetParameter<Rml::String>("value", "");
    const auto parameters = named_values(e.GetParameters());
    auto pos = e.GetUnprojectedMouseScreenPos();
    const auto* target = e.GetTargetElement();
    const auto* current = e.GetCurrentElement();
    EventData data{e.GetType().c_str(), target->GetId().c_str(), current ? current->GetId().c_str() : "",
                   value.c_str(), parameters.data(), parameters.size(), int(e.GetId()), int(e.GetPhase()),
                   e.IsInterruptible(), e.IsPropagating(), e.IsImmediatePropagating(), pos.x, pos.y,
                   target_endpoint, current_endpoint, drag_source};
    return callback(&data);
}
} // namespace sharp
