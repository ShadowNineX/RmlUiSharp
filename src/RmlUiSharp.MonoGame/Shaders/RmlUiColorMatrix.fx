#include "RmlUiProfiles.fxh"

float4x4 Projection;
float4 Red;
float4 Green;
float4 Blue;

#ifdef OPENGL
Texture2D SourceTexture;
sampler2D SourceSampler : register(s0) = sampler_state
{
    Texture = <SourceTexture>;
};
#define SAMPLE_SOURCE(uv) tex2D(SourceSampler, uv)
#else
Texture2D SourceTexture : register(t0);
SamplerState SourceSampler : register(s0);
#define SAMPLE_SOURCE(uv) SourceTexture.Sample(SourceSampler, uv)
#endif

struct VertexOutput
{
    float2 TexCoord : TEXCOORD0;
    float4 Position : POSITION_OUT;
};

VertexOutput TransformVertex(float4 position : POSITION0, float2 texCoord : TEXCOORD0)
{
    VertexOutput output;
    output.Position = mul(position, Projection);
    output.TexCoord = texCoord;
    return output;
}

float4 TransformColor(float2 texCoord : TEXCOORD0) : COLOR_OUT
{
    float4 source = SAMPLE_SOURCE(texCoord);
    float3 rgb = float3(dot(Red, source), dot(Green, source), dot(Blue, source));
    return float4(rgb, source.a);
}

technique ColorMatrix
{
    pass Apply
    {
        VertexShader = compile VS_PROFILE TransformVertex();
        PixelShader = compile PS_PROFILE TransformColor();
    }
}
