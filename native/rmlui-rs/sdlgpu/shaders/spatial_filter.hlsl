#if defined(RML_SPIRV)
#define COMBINED_BINDING [[vk::combinedImageSampler]][[vk::binding(0, 2)]]
#define COLOR_LOCATION [[vk::location(0)]]
#define UV_LOCATION [[vk::location(1)]]
#else
#define COMBINED_BINDING
#define COLOR_LOCATION
#define UV_LOCATION
#endif

COMBINED_BINDING Texture2D<float4> SourceTexture : register(t0, space2);
COMBINED_BINDING SamplerState SourceSampler : register(s0, space2);

cbuffer SpatialFilter : register(b0, space3) {
    float4 Bounds;
    float4 Destination;
    float4 Control; // operation, blur axis or shadow offset, upscale factor
    float4 Weights;
    float4 ShadowColor;
};

float4 bounded(float2 pixel, float2 size) {
    if (any(pixel < Bounds.xy + 0.499) || any(pixel > Bounds.zw - 0.499))
        return 0.0;
    return SourceTexture.SampleLevel(SourceSampler, clamp(pixel, Bounds.xy + 0.5, Bounds.zw - 0.5) / size, 0.0);
}

float4 bounded_bilinear(float2 pixel, float2 size) {
    const float2 texel = floor(pixel - 0.5) + 0.5;
    const float2 f = pixel - texel;
    return lerp(
        lerp(bounded(texel, size), bounded(texel + float2(1, 0), size), f.x),
        lerp(bounded(texel + float2(0, 1), size), bounded(texel + float2(1, 1), size), f.x),
        f.y);
}

float4 main(COLOR_LOCATION float4 color : TEXCOORD0, UV_LOCATION float2 uv : TEXCOORD1) : SV_Target0 {
    uint width, height;
    SourceTexture.GetDimensions(width, height);
    const float2 size = float2(width, height);
    const float2 pixel = uv * size;
    const int op = int(Control.x);
    if (op == 1) return color * bounded(pixel * 2.0, size);
    if (op == 2) {
        const float factor = Control.w;
        const float2 scaled = pixel / factor;
        const bool inside_aligned_region = all(scaled >= Bounds.xy) && all(scaled < Bounds.zw);
        const float2 stretched = Bounds.xy + (pixel - Destination.xy) * (Bounds.zw - Bounds.xy) / (Destination.zw - Destination.xy);
        return color * bounded_bilinear(inside_aligned_region ? scaled : stretched, size);
    }
    if (op == 3) return color * ShadowColor * bounded(pixel - Control.yz, size).a;

    float4 result = Weights.x * bounded(pixel, size);
    [unroll]
    for (int i = 1; i < 4; ++i) {
        const float2 step = Control.yz * float(i);
        result += Weights[i] * (bounded(pixel + step, size) + bounded(pixel - step, size));
    }
    return color * result;
}
