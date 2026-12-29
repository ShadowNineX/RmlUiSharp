#pragma once

#include <RmlUi/Core/Factory.h>

namespace Rml::SharpLuaTags {

struct Slot {
    ElementInstancer* instancer = nullptr;
    bool present = false;
};

// Names are already canonicalized using StringUtilities::ToLower.
RMLUICORE_API Slot GetExactSlot(const String& name) noexcept;
RMLUICORE_API void RestoreExactSlot(const String& name, ElementInstancer* expected, Slot previous) noexcept;

} // namespace Rml::SharpLuaTags
