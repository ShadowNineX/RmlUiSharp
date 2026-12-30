#pragma once

#include <cstdint>

namespace Rml {
class Context;
class DataVariable;
class Variant;
}

namespace sharp {

enum class DataVariableWriteResult : int32_t { Unrecognized, Rejected, Written, InvalidText };
// A null input identifies a string that did not survive the managed UTF-8 transfer.
using DataVariableWriter = DataVariableWriteResult (*)(Rml::Context&, Rml::DataVariable&, const Rml::Variant*) noexcept;

} // namespace sharp
