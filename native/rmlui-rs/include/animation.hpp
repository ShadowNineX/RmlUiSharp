#pragma once

#include "rust/cxx.h"
#include <RmlUi/Core/Element.h>
#include <RmlUi/Core/Property.h>
#include <RmlUi/Core/PropertyDefinition.h>
#include <RmlUi/Core/StyleSheetSpecification.h>
#include <RmlUi/Core/Tween.h>
#include <cmath>
#include <stdexcept>

namespace sharp {
inline void check_curves(int incoming, int outgoing) {
    if (incoming < Rml::Tween::None || incoming >= Rml::Tween::Count ||
        outgoing < Rml::Tween::None || outgoing >= Rml::Tween::Count ||
        (incoming == Rml::Tween::Callback && outgoing != Rml::Tween::None && outgoing != Rml::Tween::Callback) ||
        (outgoing == Rml::Tween::Callback && incoming != Rml::Tween::None && incoming != Rml::Tween::Callback))
        throw std::invalid_argument("Invalid incoming or outgoing tween curve.");
}

inline Rml::Tween make_tween(int incoming, int outgoing, size_t callback) {
    check_curves(incoming, outgoing);
    if (incoming == Rml::Tween::Callback || outgoing == Rml::Tween::Callback) {
        if (!callback) throw std::invalid_argument("A custom tween requires a callback.");
        auto direction = incoming == Rml::Tween::None ? Rml::Tween::Out :
                         outgoing == Rml::Tween::None ? Rml::Tween::In : Rml::Tween::InOut;
        return Rml::Tween(reinterpret_cast<Rml::Tween::CallbackFnc>(callback), direction);
    }
    if (callback) throw std::invalid_argument("A built-in tween cannot use a callback.");
    return Rml::Tween(static_cast<Rml::Tween::Type>(incoming), static_cast<Rml::Tween::Type>(outgoing));
}

inline rust::String tween_name(int incoming, int outgoing) {
    check_curves(incoming, outgoing);
    return Rml::Tween(static_cast<Rml::Tween::Type>(incoming), static_cast<Rml::Tween::Type>(outgoing)).to_string();
}

inline float evaluate_tween(int incoming, int outgoing, size_t callback, float progress) {
    if (!std::isfinite(progress) || progress < 0 || progress > 1)
        throw std::invalid_argument("Tween progress must be between zero and one.");
    return make_tween(incoming, outgoing, callback)(progress);
}

inline void check_animation(float seconds, float delay, int iterations) {
    if (!std::isfinite(seconds) || seconds <= 0 || !std::isfinite(delay) ||
        (iterations != -1 && iterations <= 0))
        throw std::invalid_argument("Invalid animation parameters.");
}

inline bool animate_property(Rml::Element& element, rust::Str property, rust::Str target, float seconds,
    int incoming, int outgoing, size_t callback, int iterations, bool alternate, float delay, rust::Str start, bool has_start, bool key) {
    check_animation(seconds, delay, iterations);
    const Rml::String name(property.data(), property.size());
    const auto* definition = Rml::StyleSheetSpecification::GetProperty(name);
    if (!definition) return false;
    Rml::Property value;
    if (!definition->ParseValue(value, Rml::String(target.data(), target.size()))) return false;
    Rml::Property initial;
    if (has_start && !definition->ParseValue(initial, Rml::String(start.data(), start.size()))) return false;
    const auto tween = make_tween(incoming, outgoing, callback);
    return key ? element.AddAnimationKey(name, value, seconds, tween)
               : element.Animate(name, value, seconds, tween, iterations, alternate, delay, has_start ? &initial : nullptr);
}
} // namespace sharp
