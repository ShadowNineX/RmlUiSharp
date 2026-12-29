#pragma once

#include <cstdint>
#include <limits>

namespace sharp {

// Reserved native effect configuration to defer a failed managed preparation.
inline constexpr uintptr_t font_effects_retry = (std::numeric_limits<uintptr_t>::max)();

} // namespace sharp
