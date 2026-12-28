#pragma once

#include <RmlUi/Core/Math.h>
#include <cmath>
#include <cstdint>

namespace sharp {

inline float rml_random_real(float maximum) {
    return std::isfinite(maximum) && maximum >= 0.f ? Rml::Math::RandomReal(maximum) : 0.f;
}

inline int32_t rml_random_integer(int32_t maximum) {
    return maximum > 0 ? Rml::Math::RandomInteger(maximum) : 0;
}

inline bool rml_random_bool() {
    return Rml::Math::RandomBool();
}

} // namespace sharp
