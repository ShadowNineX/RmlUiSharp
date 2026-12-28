#include <metal_stdlib>
using namespace metal;

struct GradientInput {
    float4 color [[user(locn0)]];
    float2 uv [[user(locn1)]];
};

struct Gradient {
    float4 control;
    float4 axis;
    float4 positions[4];
    float4 colors[16];
};

static float position(constant Gradient& gradient, int i) {
    return gradient.positions[i / 4][i % 4];
}

fragment float4 main0(GradientInput input [[stage_in]], constant Gradient& gradient [[buffer(0)]]) {
    const int kind = int(gradient.control.x);
    const int count = int(gradient.control.y);
    const float first = position(gradient, 0);
    const float last = position(gradient, count - 1);
    if (kind == 3 || count == 1 || (gradient.control.z != 0.0f && last <= first))
        return input.color * gradient.colors[count - 1];

    const float2 d = input.uv - gradient.axis.xy;
    const float2 v = gradient.axis.zw;
    float t;
    if (kind == 0) {
        t = dot(v, d);
    } else if (kind == 1) {
        const float2 radial = v * d;
        const float scale = max(abs(radial.x), abs(radial.y));
        t = scale <= 0.0f ? 0.0f : scale * length(radial / scale);
    } else {
        const float scale = max(abs(d.x), abs(d.y));
        const float2 delta = scale <= 0.0f ? float2(0.0f) : d / scale;
        const float2 rotation = float2(v.x * delta.x + v.y * delta.y, -v.y * delta.x + v.x * delta.y);
        t = scale <= 0.0f ? 0.5f : 0.5f + atan2(-rotation.x, rotation.y) / (2.0f * 3.141592653589793f);
    }
    if (!isfinite(t)) t = t < 0.0f ? first : last;
    else if (gradient.control.z != 0.0f) {
        const float phase = (t - first) / (last - first);
        t = isfinite(phase) ? mix(first, last, fract(phase)) : last;
    }

    float4 result = gradient.colors[0];
    for (int i = 1; i < count; ++i) {
        const float a = position(gradient, i - 1);
        const float b = position(gradient, i);
        const float amount = t >= b ? 1.0f : (t <= a ? 0.0f : smoothstep(a, b, t));
        result = mix(result, gradient.colors[i], amount);
    }
    return input.color * result;
}
