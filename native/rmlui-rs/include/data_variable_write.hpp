#pragma once

#include <cstddef>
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
using DataVariablePathWriter = DataVariableWriteResult (*)(Rml::Context&, Rml::DataVariable&, const Rml::Variant*,
    size_t, const Rml::Variant*) noexcept;

enum class DataVariableInspection : int32_t { ScalarLeaf, RawSequenceLength, MaterializeScalarLeaf };
enum class DataVariableInspectionResult : int32_t { Unrecognized, Rejected, Inspected };
using DataVariableInspector = DataVariableInspectionResult (*)(Rml::Context&, Rml::DataVariable&, const Rml::Variant*,
    size_t, DataVariableInspection, Rml::Variant&) noexcept;
using DataVariablePathMaterializer = DataVariableInspectionResult (*)(Rml::Context&, Rml::DataVariable&, const Rml::Variant*,
    size_t) noexcept;

} // namespace sharp
