#pragma once
#include "styles.hpp"
#include <RmlUi/Core/Animation.h>
#include <RmlUi/Core/ComputedValues.h>
#include <RmlUi/Core/Transform.h>

namespace sharp {
RMLUICORE_API void send_computed_style(Rml::Element& element, WriteProperty write, uintptr_t destination);
RMLUICORE_API int64_t send_computed_motion(Rml::Element& element, uintptr_t destination, uintptr_t animation, uintptr_t transition, uintptr_t transform);
RMLUICORE_API void send_transform(const Rml::Transform& transform, uintptr_t destination, uintptr_t writer);
#ifdef SHARP_COMPUTED_STYLE_IMPLEMENTATION
inline Rml::Property computed_length(Rml::Style::LengthPercentageAuto value) {
    if (value.type == Rml::Style::LengthPercentageAuto::Auto) return Rml::Property(Rml::String("auto"), Rml::Unit::KEYWORD);
    return Rml::Property(value.value, value.type == Rml::Style::LengthPercentageAuto::Percentage ? Rml::Unit::PERCENT : Rml::Unit::PX);
}
inline Rml::Property computed_length(Rml::Style::LengthPercentage value) {
    return Rml::Property(value.value, value.type == Rml::Style::LengthPercentage::Percentage ? Rml::Unit::PERCENT : Rml::Unit::PX);
}
inline Rml::Property computed_number(Rml::Style::NumberAuto value) {
    if (value.type == Rml::Style::NumberAuto::Auto) return Rml::Property(Rml::String("auto"), Rml::Unit::KEYWORD);
    return Rml::Property(value.value, Rml::Unit::NUMBER);
}
void send_computed_style(Rml::Element& element, WriteProperty write, uintptr_t destination) {
    const auto& v = element.GetComputedValues();
    const auto emit = [&](const char* name, Rml::Property property) { send_property(write, destination, name, property); };
    const auto px = [&](const char* name, float value) { emit(name, Rml::Property(value, Rml::Unit::PX)); };
    const auto number = [&](const char* name, float value) { emit(name, Rml::Property(value, Rml::Unit::NUMBER)); };
    const auto color = [&](const char* name, Rml::Colourb value) { emit(name, Rml::Property(value, Rml::Unit::COLOUR)); };
    const auto string = [&](const char* name, Rml::String value) { emit(name, Rml::Property(std::move(value), Rml::Unit::STRING)); };
    const auto flag = [&](const char* name, bool value) { emit(name, Rml::Property(value, Rml::Unit::KEYWORD)); };
    const auto keyword = [&](const char* name, auto value) {
        Rml::Property property(value);
        // Use the native parser for keyword spelling where the cascaded property uses a keyword parser.
        if (const auto* source = element.GetProperty(name); source && source->unit == Rml::Unit::KEYWORD) {
            property.definition = source->definition;
            property.parser_index = source->parser_index;
        }
        emit(name, std::move(property));
    };
    // Native computed lengths preserve percentages and auto until layout resolves them against a containing box.
    emit("width", computed_length(v.width())); emit("height", computed_length(v.height()));
    emit("min-width", computed_length(v.min_width())); emit("max-width", computed_length(v.max_width()));
    emit("min-height", computed_length(v.min_height())); emit("max-height", computed_length(v.max_height()));
    emit("margin-top", computed_length(v.margin_top())); emit("margin-right", computed_length(v.margin_right()));
    emit("margin-bottom", computed_length(v.margin_bottom())); emit("margin-left", computed_length(v.margin_left()));
    emit("padding-top", computed_length(v.padding_top())); emit("padding-right", computed_length(v.padding_right()));
    emit("padding-bottom", computed_length(v.padding_bottom())); emit("padding-left", computed_length(v.padding_left()));
    emit("top", computed_length(v.top())); emit("right", computed_length(v.right()));
    emit("bottom", computed_length(v.bottom())); emit("left", computed_length(v.left()));
    emit("z-index", computed_number(v.z_index()));
    px("border-top-width", v.border_top_width()); px("border-right-width", v.border_right_width());
    px("border-bottom-width", v.border_bottom_width()); px("border-left-width", v.border_left_width());
    px("border-top-left-radius", v.border_top_left_radius()); px("border-top-right-radius", v.border_top_right_radius());
    px("border-bottom-right-radius", v.border_bottom_right_radius()); px("border-bottom-left-radius", v.border_bottom_left_radius());
    color("border-top-color", v.border_top_color()); color("border-right-color", v.border_right_color());
    color("border-bottom-color", v.border_bottom_color()); color("border-left-color", v.border_left_color());
    color("background-color", v.background_color()); color("image-color", v.image_color()); color("color", v.color());
    keyword("box-sizing", v.box_sizing()); keyword("display", v.display()); keyword("position", v.position());
    keyword("float", v.float_()); keyword("clear", v.clear()); keyword("overflow-x", v.overflow_x());
    keyword("overflow-y", v.overflow_y()); keyword("visibility", v.visibility());
    // Computed typography and input styles, rather than raw specified lengths or inherited declarations.
    string("font-family", v.font_family()); string("cursor", v.cursor()); string("language", v.language());
    px("font-size", v.font_size()); px("letter-spacing", v.letter_spacing());
    number("font-weight", float(v.font_weight())); keyword("font-style", v.font_style()); keyword("font-kerning", v.font_kerning());
    keyword("pointer-events", v.pointer_events()); keyword("focus", v.focus()); keyword("text-align", v.text_align());
    keyword("text-decoration", v.text_decoration()); keyword("text-transform", v.text_transform());
    keyword("white-space", v.white_space()); keyword("word-break", v.word_break()); keyword("direction", v.direction());
    number("opacity", v.opacity());
    const auto line_height = v.line_height();
    px("line-height", line_height.value);
    emit("@line-height-inheritance", Rml::Property(line_height.inherit_value,
        line_height.inherit_type == Rml::Style::LineHeight::Number ? Rml::Unit::NUMBER : Rml::Unit::PX));
    const auto vertical = v.vertical_align();
    if (vertical.type == Rml::Style::VerticalAlign::Length) px("vertical-align", vertical.value);
    else keyword("vertical-align", vertical.type);
    const auto text_overflow = v.text_overflow();
    if (text_overflow == Rml::Style::TextOverflow::String) string("text-overflow", v.text_overflow_string());
    else keyword("text-overflow", text_overflow);
    const auto clip = v.clip();
    if (clip.GetType() == Rml::Style::Clip::Type::Number) number("clip", float(clip.GetNumber()));
    else keyword("clip", clip.GetType());
    keyword("drag", v.drag()); keyword("tab-index", v.tab_index()); keyword("overscroll-behavior", v.overscroll_behavior());
    px("scrollbar-margin", v.scrollbar_margin());
    keyword("align-content", v.align_content()); keyword("align-items", v.align_items()); keyword("align-self", v.align_self());
    keyword("flex-direction", v.flex_direction()); keyword("flex-wrap", v.flex_wrap()); keyword("justify-content", v.justify_content());
    number("flex-grow", v.flex_grow()); number("flex-shrink", v.flex_shrink()); emit("flex-basis", computed_length(v.flex_basis()));
    emit("row-gap", computed_length(v.row_gap())); emit("column-gap", computed_length(v.column_gap()));
    px("perspective", v.perspective()); emit("perspective-origin-x", computed_length(v.perspective_origin_x()));
    emit("perspective-origin-y", computed_length(v.perspective_origin_y())); emit("transform-origin-x", computed_length(v.transform_origin_x()));
    emit("transform-origin-y", computed_length(v.transform_origin_y())); px("transform-origin-z", v.transform_origin_z());
    // These are computed flags, not RCSS properties. No engine-owned pointer crosses the ABI.
    flag("@has-decorator", v.has_decorator()); flag("@has-font-effect", v.has_font_effect());
    flag("@has-mask-image", v.has_mask_image()); flag("@has-filter", v.has_filter()); flag("@has-backdrop-filter", v.has_backdrop_filter());
    flag("@has-box-shadow", v.has_box_shadow()); flag("@has-local-transform", v.has_local_transform());
    flag("@has-local-perspective", v.has_local_perspective());
}

namespace {
struct ComputedAnimationData {
    const char* name;
    const char* tween;
    float duration, delay;
    int iterations, alternate, paused;
};

struct ComputedTransitionData {
    const char* tween;
    float duration, delay, reverse_adjustment_factor;
    int id;
};

struct ComputedTransformOperand {
    float number;
    int unit;
};

using TransformOperands = Rml::Array<ComputedTransformOperand, 17>;

template <typename Data>
using WriteComputedMotion = int (*)(uintptr_t, const Data*);
using WriteComputedTransform = int (*)(uintptr_t, int, const ComputedTransformOperand*, int);

template <size_t N>
int copy_operands(TransformOperands& result, const Rml::Array<Rml::NumericValue, N>& numbers) {
    for (size_t i = 0; i < N; ++i)
        result[i] = {numbers[i].number, int(numbers[i].unit)};
    return int(N);
}

template <size_t N>
int copy_operands(TransformOperands& result, const Rml::Array<float, N>& numbers, size_t angles = 0) {
    for (size_t i = 0; i < N; ++i)
        result[i] = {numbers[i], int(i >= N - angles ? Rml::Unit::RAD : Rml::Unit::NUMBER)};
    return int(N);
}

int copy_decomposed_transform(TransformOperands& result, const Rml::Transforms::DecomposedMatrix4& matrix) {
    const auto& p = matrix.perspective;
    const auto& q = matrix.quaternion;
    const auto& t = matrix.translation;
    const auto& s = matrix.scale;
    const auto& k = matrix.skew;
    const Rml::Array<float, 17> components{p.x, p.y, p.z, p.w, q.x, q.y, q.z, q.w, t.x, t.y, t.z, s.x, s.y, s.z, k.x, k.y, k.z};
    return copy_operands(result, components);
}

int copy_transform_operands(TransformOperands& result, const Rml::TransformPrimitive& p) {
    using Primitive = Rml::TransformPrimitive;
    switch (p.type) {
    case Primitive::MATRIX2D: return copy_operands(result, p.matrix_2d.values);
    case Primitive::MATRIX3D: return copy_operands(result, p.matrix_3d.values);
    case Primitive::TRANSLATEX: return copy_operands(result, p.translate_x.values);
    case Primitive::TRANSLATEY: return copy_operands(result, p.translate_y.values);
    case Primitive::TRANSLATEZ: return copy_operands(result, p.translate_z.values);
    case Primitive::TRANSLATE2D: return copy_operands(result, p.translate_2d.values);
    case Primitive::TRANSLATE3D: return copy_operands(result, p.translate_3d.values);
    case Primitive::SCALEX: return copy_operands(result, p.scale_x.values);
    case Primitive::SCALEY: return copy_operands(result, p.scale_y.values);
    case Primitive::SCALEZ: return copy_operands(result, p.scale_z.values);
    case Primitive::SCALE2D: return copy_operands(result, p.scale_2d.values);
    case Primitive::SCALE3D: return copy_operands(result, p.scale_3d.values);
    case Primitive::ROTATEX: return copy_operands(result, p.rotate_x.values, 1);
    case Primitive::ROTATEY: return copy_operands(result, p.rotate_y.values, 1);
    case Primitive::ROTATEZ: return copy_operands(result, p.rotate_z.values, 1);
    case Primitive::ROTATE2D: return copy_operands(result, p.rotate_2d.values, 1);
    case Primitive::ROTATE3D: return copy_operands(result, p.rotate_3d.values, 1);
    case Primitive::SKEWX: return copy_operands(result, p.skew_x.values, 1);
    case Primitive::SKEWY: return copy_operands(result, p.skew_y.values, 1);
    case Primitive::SKEW2D: return copy_operands(result, p.skew_2d.values, 2);
    case Primitive::PERSPECTIVE: return copy_operands(result, p.perspective.values);
    case Primitive::DECOMPOSEDMATRIX4: return copy_decomposed_transform(result, p.decomposed_matrix_4);
    }
    throw std::logic_error("Unknown transform primitive.");
}
} // namespace

void send_transform(const Rml::Transform& transform, uintptr_t destination, uintptr_t writer) {
    if (!destination || !writer)
        throw std::invalid_argument("Transform inspection requires a destination and writer.");
    const auto write = reinterpret_cast<WriteComputedTransform>(writer);
    for (const auto& primitive : transform.GetPrimitives()) {
        TransformOperands operands;
        const int count = copy_transform_operands(operands, primitive);
        if (!write(destination, int(primitive.type), operands.data(), count))
            throw std::runtime_error("Could not return a transform primitive.");
    }
}

int64_t send_computed_motion(Rml::Element& element, uintptr_t destination, uintptr_t animation, uintptr_t transition, uintptr_t transform) {
    if (!destination || !animation || !transition || !transform)
        throw std::invalid_argument("Computed style motion requires a destination and writers.");
    const auto write_animation = reinterpret_cast<WriteComputedMotion<ComputedAnimationData>>(animation);
    const auto write_transition = reinterpret_cast<WriteComputedMotion<ComputedTransitionData>>(transition);
    const auto& values = element.GetComputedValues();
    if (const auto* animations = values.animation()) {
        for (const auto& entry : *animations) {
            const auto tween = entry.tween.to_string();
            const ComputedAnimationData data{entry.name.c_str(), tween.c_str(), entry.duration, entry.delay,
                entry.num_iterations, int(entry.alternate), int(entry.paused)};
            if (!write_animation(destination, &data)) throw std::runtime_error("Could not return a computed animation.");
        }
    }
    if (const auto transform_value = values.transform())
        send_transform(*transform_value, destination, transform);
    const auto* transitions = values.transition();
    if (!transitions || transitions->none) return 0;
    for (const auto& entry : transitions->transitions) {
        const auto tween = entry.tween.to_string();
        const ComputedTransitionData data{tween.c_str(), entry.duration, entry.delay, entry.reverse_adjustment_factor, int(entry.id)};
        if (!write_transition(destination, &data)) throw std::runtime_error("Could not return a computed transition.");
    }
    return transitions->all ? 1 : 2;
}
#endif
} // namespace sharp
