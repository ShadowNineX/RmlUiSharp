#pragma once

#include <RmlUi/Core/Header.h>
#include <RmlUi/Core/Types.h>

namespace sharp {

bool try_read_inner_markup(const Rml::Element& element, Rml::String& markup);
bool try_set_inner_markup(Rml::Element& element, const Rml::String& markup);

// A null target reports a failed read, including a child read during serialization.
RMLUICORE_API void report_inner_markup_failure(const Rml::Element* write_target) noexcept;

} // namespace sharp
