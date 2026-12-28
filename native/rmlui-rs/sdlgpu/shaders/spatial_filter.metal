#include <metal_stdlib>
using namespace metal;

struct SpatialFilterInput {
    float4 color [[user(locn0)]];
    float2 uv [[user(locn1)]];
};

struct SpatialFilter {
    float4 bounds;
    float4 destination;
    float4 control;
    float4 weights;
    float4 shadow_color;
};

static float4 bounded(texture2d<float> source, sampler source_sampler, float4 bounds, float2 pixel, float2 size) {
    if (any(pixel < bounds.xy + 0.499f) || any(pixel > bounds.zw - 0.499f))
        return float4(0.0f);
    return source.sample(source_sampler, clamp(pixel, bounds.xy + 0.5f, bounds.zw - 0.5f) / size, level(0.0f));
}

static float4 bounded_bilinear(texture2d<float> source, sampler source_sampler, float4 bounds, float2 pixel, float2 size) {
    const float2 texel = floor(pixel - 0.5f) + 0.5f;
    const float2 f = pixel - texel;
    return mix(
        mix(bounded(source, source_sampler, bounds, texel, size),
            bounded(source, source_sampler, bounds, texel + float2(1, 0), size), f.x),
        mix(bounded(source, source_sampler, bounds, texel + float2(0, 1), size),
            bounded(source, source_sampler, bounds, texel + float2(1, 1), size), f.x), f.y);
}

fragment float4 main0(SpatialFilterInput input [[stage_in]], texture2d<float> source [[texture(0)]],
    sampler source_sampler [[sampler(0)]], constant SpatialFilter& filter [[buffer(0)]]) {
    const float2 size = float2(source.get_width(), source.get_height());
    const float2 pixel = input.uv * size;
    const int op = int(filter.control.x);
    if (op == 1) return input.color * bounded(source, source_sampler, filter.bounds, pixel * 2.0f, size);
    if (op == 2) {
        const float2 scaled = pixel / filter.control.w;
        const bool aligned = all(scaled >= filter.bounds.xy) && all(scaled < filter.bounds.zw);
        const float2 stretched = filter.bounds.xy + (pixel - filter.destination.xy) *
            (filter.bounds.zw - filter.bounds.xy) / (filter.destination.zw - filter.destination.xy);
        return input.color * bounded_bilinear(source, source_sampler, filter.bounds, aligned ? scaled : stretched, size);
    }
    if (op == 3)
        return input.color * filter.shadow_color *
            bounded(source, source_sampler, filter.bounds, pixel - filter.control.yz, size).a;

    float4 result = filter.weights.x * bounded(source, source_sampler, filter.bounds, pixel, size);
    for (int i = 1; i < 4; ++i) {
        const float2 step = filter.control.yz * float(i);
        result += filter.weights[i] * (bounded(source, source_sampler, filter.bounds, pixel + step, size) +
            bounded(source, source_sampler, filter.bounds, pixel - step, size));
    }
    return input.color * result;
}
