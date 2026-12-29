#pragma once

#include <RmlUi/Core/Animation.h>
#include <RmlUi/Core/DecorationTypes.h>
#include <RmlUi/Core/Variant.h>
#include <cstddef>
#include <cstdint>
#include <cstring>
#include <stdexcept>
#include <utility>

namespace sharp {

// Keep this wire format independent of the layout of RmlUi's color, numeric and list structs.
struct VariantNumber {
    float value;
    int32_t unit;

    static VariantNumber from(Rml::NumericValue value) noexcept { return {value.number, int32_t(value.unit)}; }
    Rml::NumericValue to_native() const noexcept { return {value, Rml::Unit(unit)}; }
};

struct VariantColor {
    uint8_t red, green, blue, alpha;

    static VariantColor from(Rml::ColourbPremultiplied value) noexcept {
        return {value.red, value.green, value.blue, value.alpha};
    }

    Rml::ColourbPremultiplied to_native() const noexcept { return {red, green, blue, alpha}; }
};

struct VariantColorStop {
    VariantNumber position;
    VariantColor color;

    static VariantColorStop from(const Rml::ColorStop& stop) noexcept {
        return {VariantNumber::from(stop.position), VariantColor::from(stop.color)};
    }

    Rml::ColorStop to_native() const noexcept { return {color.to_native(), position.to_native()}; }
};

struct VariantBoxShadow {
    VariantColor color;
    VariantNumber offset_x, offset_y, blur_radius, spread_distance;
    int32_t inset;

    static VariantBoxShadow from(const Rml::BoxShadow& shadow) noexcept {
        return {VariantColor::from(shadow.color), VariantNumber::from(shadow.offset_x), VariantNumber::from(shadow.offset_y),
            VariantNumber::from(shadow.blur_radius), VariantNumber::from(shadow.spread_distance), int32_t(shadow.inset)};
    }

    Rml::BoxShadow to_native() const noexcept {
        return {color.to_native(), offset_x.to_native(), offset_y.to_native(), blur_radius.to_native(),
            spread_distance.to_native(), inset != 0};
    }
};

struct VariantTransitionSnapshot {
    int32_t id;
    float duration, delay, reverse_adjustment_factor;
    char tween[64];

    static VariantTransitionSnapshot from(const Rml::Transition& transition) {
        VariantTransitionSnapshot result{int32_t(transition.id), transition.duration, transition.delay,
            transition.reverse_adjustment_factor, {}};
        const auto label = transition.tween.to_string();
        if (label.size() >= sizeof(result.tween))
            throw std::length_error("The native tween label exceeds its snapshot capacity.");
        std::memcpy(result.tween, label.data(), label.size());
        return result;
    }
};

static_assert(sizeof(VariantTransitionSnapshot) == 80);

// Name and tween storage is borrowed only while the managed entry visitor is active.
struct VariantAnimationSnapshot {
    const char* name;
    size_t name_length;
    const char* tween;
    float duration, delay;
    int32_t iterations, alternate, paused;
};

struct VariantAnimationSink {
    intptr_t destination;
    int (*append)(intptr_t, const VariantAnimationSnapshot*);
};

inline int visit_variant_animations(const void* source, void* destination, size_t count) noexcept {
    if (!source || !destination) return 0;
    try {
        const auto& animations = *static_cast<const Rml::AnimationList*>(source);
        const auto& sink = *static_cast<const VariantAnimationSink*>(destination);
        if (!sink.append || count != animations.size()) return 0;
        for (const auto& animation : animations) {
            const auto tween = animation.tween.to_string();
            const VariantAnimationSnapshot entry{animation.name.data(), animation.name.size(), tween.c_str(),
                animation.duration, animation.delay, animation.num_iterations, int32_t(animation.alternate), int32_t(animation.paused)};
            if (!sink.append(sink.destination, &entry)) return 0;
        }
        return 1;
    } catch (...) { return 0; }
}

static_assert(sizeof(VariantColorStop) == 12);
static_assert(sizeof(VariantBoxShadow) == 40);

template<typename Wire, typename List>
int copy_variant_items(const void* source, void* destination, size_t count) noexcept {
    if (!source || (count != 0 && !destination)) return 0;
    try {
        const auto& list = *static_cast<const List*>(source);
        if (count != list.size()) return 0;
        auto* bytes = static_cast<unsigned char*>(destination);
        for (size_t i = 0; i < count; ++i) {
            const Wire item = Wire::from(list[i]);
            std::memcpy(bytes + i * sizeof(Wire), &item, sizeof(Wire));
        }
        return 1;
    } catch (...) { return 0; }
}

template<typename Wire, typename List>
int assign_variant_items(Rml::Variant& variant, const void* source, size_t count) {
    if (count != 0 && !source) return 0;
    const auto* bytes = static_cast<const unsigned char*>(source);
    List list;
    list.reserve(count);
    for (size_t i = 0; i < count; ++i) {
        Wire item{};
        std::memcpy(&item, bytes + i * sizeof(Wire), sizeof(Wire));
        list.push_back(item.to_native());
    }
    variant = std::move(list);
    return 1;
}

} // namespace sharp
