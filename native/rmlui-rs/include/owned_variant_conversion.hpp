#pragma once

#include "event.hpp"
#include "variant_parsing.hpp"
#include <cmath>

namespace sharp {

// Native snapshots may carry numbers that did not pass the public managed list constructors.
inline bool finite_owned_decoration_components(const Rml::Variant& value) {
    using V = Rml::Variant;
    if (value.GetType() == V::COLORSTOPLIST) {
        for (const auto& stop : value.GetReference<Rml::ColorStopList>())
            if (!std::isfinite(stop.position.number)) return false;
    } else if (value.GetType() == V::BOXSHADOWLIST) {
        for (const auto& shadow : value.GetReference<Rml::BoxShadowList>())
            if (!std::isfinite(shadow.offset_x.number) || !std::isfinite(shadow.offset_y.number) ||
                !std::isfinite(shadow.blur_radius.number) || !std::isfinite(shadow.spread_distance.number)) return false;
    }
    return true;
}

// Convert a managed snapshot without borrowing the live Engine or its callback table.
// The visitor copies the result before its local storage goes out of scope.
inline int convert_owned_variant(size_t source, int kind, size_t destination, size_t visitor) noexcept {
    using V = Rml::Variant;
    using Write = int (*)(uintptr_t, const VariantData*);
    const auto* input = reinterpret_cast<const VariantData*>(source);
    const auto write = reinterpret_cast<Write>(visitor);
    if (!input || !write) return -1;

    try {
        V converted;
        if (kind == V::STRING) {
            // These converters are defined for the supported wire values and operate on owned storage.
            switch (input->type) {
            case V::BOOL: case V::BYTE: case V::CHAR: case V::INT: case V::UINT:
            case V::INT64: case V::UINT64: case V::FLOAT: case V::DOUBLE:
            case V::VECTOR2: case V::VECTOR3: case V::VECTOR4: case V::COLOURB: case V::COLOURF:
            case V::COLORSTOPLIST: case V::BOXSHADOWLIST:
                break;
            default: return 0;
            }
            V value;
            if (!VariantData::assign(&value, input) || !finite_owned_decoration_components(value)) return 0;
            Rml::String text;
            if (!value.GetInto(text)) return 0;
            converted = std::move(text);
        } else {
            // RCSS named colors use a parser registry owned by the UI session.
            if (input->type != V::STRING || !input->text || kind == V::COLOURB) return 0;
            if (!parse_variant_text(input->text, kind, converted)) return 0;
        }

        const auto result = VariantData::from(converted, nullptr);
        return write(destination, &result) ? 1 : -1;
    } catch (...) {
        return -1;
    }
}

} // namespace sharp
