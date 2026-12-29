#pragma once

#include <RmlUi/Core/Header.h>
#include <cstdint>

namespace Rml::SharpFlexShorthand {

// Lives in Core so the managed parser and the native declaration see the same thread-local state.
RMLUICORE_API uint64_t ParserFailureVersion() noexcept;
RMLUICORE_API void ReportParserFailure() noexcept;

} // namespace Rml::SharpFlexShorthand
