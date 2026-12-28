#pragma once

#include <RmlUi/Core/Transform.h>
#include <array>
#include <cmath>
#include <cstddef>
#include <cstdint>
#include <limits>
#include <stdexcept>

namespace sharp {
struct TransformPrimitiveData {
    int32_t kind, count;
    std::array<Rml::NumericValue, 16> operands;
};

static_assert(sizeof(Rml::NumericValue) == 8 && offsetof(TransformPrimitiveData, operands) == 8);
static_assert(sizeof(TransformPrimitiveData) == 136);

template <typename Primitive, size_t Count>
Rml::TransformPrimitive make_transform_primitive(const TransformPrimitiveData& input, Rml::Unit units,
                                                 Rml::Unit last_units = Rml::Unit::UNKNOWN) {
    if (input.count != int32_t(Count))
        throw std::invalid_argument("Incorrect number of transform operands.");
    for (size_t i = 0; i < Count; ++i) {
        const auto& operand = input.operands[i];
        const auto unit = uint32_t(operand.unit);
        const auto allowed = last_units != Rml::Unit::UNKNOWN && i + 1 == Count ? last_units : units;
        if (!std::isfinite(operand.number) || !unit || (unit & (unit - 1)) || !Rml::Any(allowed & operand.unit))
            throw std::invalid_argument("Invalid transform operand number or unit.");
    }
    return Primitive(input.operands.data());
}

inline Rml::TransformPrimitive make_transform_primitive(const TransformPrimitiveData& input) {
    using Kind = Rml::TransformPrimitive;
    using Rml::Unit;
    using namespace Rml::Transforms;
    switch (input.kind) {
    case Kind::MATRIX2D: return make_transform_primitive<Matrix2D, 6>(input, Unit::NUMBER);
    case Kind::MATRIX3D: return make_transform_primitive<Matrix3D, 16>(input, Unit::NUMBER);
    case Kind::TRANSLATEX: return make_transform_primitive<TranslateX, 1>(input, Unit::LENGTH_PERCENT);
    case Kind::TRANSLATEY: return make_transform_primitive<TranslateY, 1>(input, Unit::LENGTH_PERCENT);
    case Kind::TRANSLATEZ: return make_transform_primitive<TranslateZ, 1>(input, Unit::LENGTH);
    case Kind::TRANSLATE2D: return make_transform_primitive<Translate2D, 2>(input, Unit::LENGTH_PERCENT);
    case Kind::TRANSLATE3D: return make_transform_primitive<Translate3D, 3>(input, Unit::LENGTH_PERCENT, Unit::LENGTH);
    case Kind::SCALEX: return make_transform_primitive<ScaleX, 1>(input, Unit::NUMBER);
    case Kind::SCALEY: return make_transform_primitive<ScaleY, 1>(input, Unit::NUMBER);
    case Kind::SCALEZ: return make_transform_primitive<ScaleZ, 1>(input, Unit::NUMBER);
    case Kind::SCALE2D: return make_transform_primitive<Scale2D, 2>(input, Unit::NUMBER);
    case Kind::SCALE3D: return make_transform_primitive<Scale3D, 3>(input, Unit::NUMBER);
    case Kind::ROTATEX: return make_transform_primitive<RotateX, 1>(input, Unit::ANGLE);
    case Kind::ROTATEY: return make_transform_primitive<RotateY, 1>(input, Unit::ANGLE);
    case Kind::ROTATEZ: return make_transform_primitive<RotateZ, 1>(input, Unit::ANGLE);
    case Kind::ROTATE2D: return make_transform_primitive<Rotate2D, 1>(input, Unit::ANGLE);
    case Kind::ROTATE3D: return make_transform_primitive<Rotate3D, 4>(input, Unit::NUMBER, Unit::ANGLE);
    case Kind::SKEWX: return make_transform_primitive<SkewX, 1>(input, Unit::ANGLE);
    case Kind::SKEWY: return make_transform_primitive<SkewY, 1>(input, Unit::ANGLE);
    case Kind::SKEW2D: return make_transform_primitive<Skew2D, 2>(input, Unit::ANGLE);
    case Kind::PERSPECTIVE: {
        auto primitive = make_transform_primitive<Perspective, 1>(input, Unit::LENGTH);
        const auto depth = primitive.perspective.values[0];
        constexpr double max_coefficient = (std::numeric_limits<float>::max)();
        if (depth.number == 0.f || (depth.unit == Unit::PX && std::abs(double(depth.number)) * max_coefficient < 1.0))
            throw std::invalid_argument("Perspective depth cannot produce a finite projection.");
        return primitive;
    }
    default: throw std::invalid_argument("Unsupported transform primitive.");
    }
}

inline Rml::Transform::PrimitiveList make_transform_primitives(const TransformPrimitiveData* input, size_t count) {
    if ((!input && count) || count > size_t((std::numeric_limits<int>::max)()))
        throw std::invalid_argument("Invalid transform primitive list.");
    Rml::Transform::PrimitiveList primitives;
    primitives.reserve(count);
    for (size_t i = 0; i < count; ++i)
        primitives.push_back(make_transform_primitive(input[i]));
    return primitives;
}
} // namespace sharp
