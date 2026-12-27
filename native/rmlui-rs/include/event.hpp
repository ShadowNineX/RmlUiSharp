#pragma once

#include <RmlUi/Core/Element.h>
#include <RmlUi/Core/Event.h>
#include <RmlUi/Core/Variant.h>
#include <cstdint>
#include <vector>

namespace sharp {

// Borrowed for the duration of a callback. No RmlUi object pointer crosses into a managed event.
struct EventParameter {
    const char* name = nullptr;
    const char* text = nullptr;
    uint64_t integer = 0;
    double number = 0;
    float x = 0, y = 0, z = 0, w = 0;
    int type = Rml::Variant::NONE;

    static EventParameter from(const Rml::Variant& v, const char* name) {
        EventParameter p;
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
        default: break; // Opaque pointers and engine-owned objects remain native.
        }
        return p;
    }

    static int insert(void* destination, const EventParameter* p) noexcept {
        if (!destination || !p || !p->name) return 0;
        try {
            auto& out = (*static_cast<Rml::Dictionary*>(destination))[p->name];
            return assign(&out, p);
        } catch (...) { return 0; }
    }

    static int assign(void* destination, const EventParameter* p) noexcept {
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
            default: return 0;
            }
            return 1;
        } catch (...) { return 0; }
    }
};

struct EventData {
    const char* type;
    const char* target;
    const char* current;
    const char* value;
    const EventParameter* parameters;
    size_t count;
    int id, phase, interruptible, propagating, immediate;
    float x, y;
};

inline std::vector<EventParameter> data_arguments(const Rml::VariantList& arguments) {
    std::vector<EventParameter> result;
    result.reserve(arguments.size());
    for (const auto& value : arguments) result.push_back(EventParameter::from(value, nullptr));
    return result;
}

template<typename Callback>
inline int visit_event(Rml::Event& e, Callback callback) {
    const auto value = e.GetParameter<Rml::String>("value", "");
    std::vector<EventParameter> parameters;
    parameters.reserve(e.GetParameters().size());
    for (const auto& pair : e.GetParameters())
        parameters.push_back(EventParameter::from(pair.second, pair.first.c_str()));
    auto pos = e.GetUnprojectedMouseScreenPos();
    const auto* current = e.GetCurrentElement();
    EventData data{e.GetType().c_str(), e.GetTargetElement()->GetId().c_str(), current ? current->GetId().c_str() : "",
                   value.c_str(), parameters.data(), parameters.size(), int(e.GetId()), int(e.GetPhase()),
                   e.IsInterruptible(), e.IsPropagating(), e.IsImmediatePropagating(), pos.x, pos.y};
    return callback(&data);
}
} // namespace sharp
