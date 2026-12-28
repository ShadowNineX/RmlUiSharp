#include <metal_stdlib>
using namespace metal;

// "Creation" by Danilo Guanabara, adapted from the RmlUi 6.3 GL3 backend.
// Copyright (c) 2008-2010 CodePoint Ltd, Shift Technology Ltd and contributors; MIT license.
struct CreationInput {
    float4 color [[user(locn0)]];
    float2 uv [[user(locn1)]];
};

fragment float4 main0(CreationInput input [[stage_in]], constant float4& control [[buffer(0)]]) {
    const float tau = 2.0f * 3.141592653589793f;
    const float2 p = (input.uv - 0.5f) * float2(control.y, 1.0f);
    const float scale = max(abs(p.x), abs(p.y));
    if (!isfinite(scale)) return float4(0.0f, 0.0f, 0.0f, input.color.a);
    const float radius = max(scale > 0.0f ? scale * length(p / scale) : 0.0f, 0.000001f);
    if (!isfinite(radius)) return float4(0.0f, 0.0f, 0.0f, input.color.a);
    const float radial_phase = radius > 1024.0f ? fmod(radius, tau / 9.0f) * 9.0f : radius * 9.0f;
    float3 result;
    for (int i = 0; i < 3; ++i) {
        const float phase = control.x + float(i) * 0.07f;
        const float2 sample_uv = input.uv + p / radius * (sin(phase) + 1.0f) * abs(sin(radial_phase - 2.0f * phase));
        result[i] = 0.01f / max(length(fract(sample_uv) - 0.5f), 0.000001f);
    }
    return float4(result / radius, input.color.a);
}
