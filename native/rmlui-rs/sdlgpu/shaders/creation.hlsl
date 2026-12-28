#if defined(RML_SPIRV)
#define COLOR_LOCATION [[vk::location(0)]]
#define UV_LOCATION [[vk::location(1)]]
#else
#define COLOR_LOCATION
#define UV_LOCATION
#endif

// "Creation" by Danilo Guanabara, adapted from the RmlUi 6.3 GL3 backend.
// Copyright (c) 2008-2010 CodePoint Ltd, Shift Technology Ltd and contributors; MIT license.
cbuffer Creation : register(b0, space3) {
    float4 Control; // elapsed phase, width / height
};

float4 main(COLOR_LOCATION float4 color : TEXCOORD0, UV_LOCATION float2 uv : TEXCOORD1) : SV_Target0 {
    const float tau = 2.0 * 3.141592653589793;
    const float2 p = (uv - 0.5) * float2(Control.y, 1.0);
    const float scale = max(abs(p.x), abs(p.y));
    if (!isfinite(scale)) return float4(0.0, 0.0, 0.0, color.a);
    const float radius = max(scale > 0.0 ? scale * length(p / scale) : 0.0, 0.000001);
    if (!isfinite(radius)) return float4(0.0, 0.0, 0.0, color.a);
    const float radial_phase = radius > 1024.0 ? fmod(radius, tau / 9.0) * 9.0 : radius * 9.0;
    float3 result;
    [unroll]
    for (int i = 0; i < 3; ++i) {
        const float phase = Control.x + float(i) * 0.07;
        const float2 sample_uv = uv + p / radius * (sin(phase) + 1.0) * abs(sin(radial_phase - 2.0 * phase));
        result[i] = 0.01 / max(length(frac(sample_uv) - 0.5), 0.000001);
    }
    return float4(result / radius, color.a);
}
