#include <metal_stdlib>
using namespace metal;

struct ColorTransformInput {
    float4 color [[user(locn0)]];
    float2 uv [[user(locn1)]];
};

struct ColorTransform {
    float4 red;
    float4 green;
    float4 blue;
};

fragment float4 main0(ColorTransformInput input [[stage_in]], texture2d<float> source [[texture(0)]],
    sampler source_sampler [[sampler(0)]], constant ColorTransform& transform [[buffer(0)]]) {
    const float4 value = input.color * source.sample(source_sampler, input.uv);
    const float3 rgb = float3(dot(transform.red, value), dot(transform.green, value), dot(transform.blue, value));
    return float4(rgb, value.a);
}
