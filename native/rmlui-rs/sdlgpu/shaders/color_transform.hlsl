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

cbuffer ColorTransform : register(b0, space3) {
    float4 Red;
    float4 Green;
    float4 Blue;
};

float4 main(COLOR_LOCATION float4 color : TEXCOORD0, UV_LOCATION float2 uv : TEXCOORD1) : SV_Target0 {
    const float4 value = color * SourceTexture.Sample(SourceSampler, uv);
    const float3 rgb = float3(dot(Red, value), dot(Green, value), dot(Blue, value));
    return float4(rgb, value.a);
}
