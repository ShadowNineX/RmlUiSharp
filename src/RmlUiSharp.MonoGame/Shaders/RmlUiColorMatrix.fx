float4x4 Projection;
float4 Red;
float4 Green;
float4 Blue;

Texture2D SourceTexture;
sampler2D SourceSampler : register(s0) = sampler_state
{
    Texture = <SourceTexture>;
};

struct VertexOutput
{
    float4 Position : POSITION0;
    float2 TexCoord : TEXCOORD0;
};

VertexOutput TransformVertex(float4 position : POSITION0, float2 texCoord : TEXCOORD0)
{
    VertexOutput output;
    output.Position = mul(position, Projection);
    output.TexCoord = texCoord;
    return output;
}

float4 TransformColor(float2 texCoord : TEXCOORD0) : COLOR0
{
    float4 source = tex2D(SourceSampler, texCoord);
    float3 rgb = float3(dot(Red, source), dot(Green, source), dot(Blue, source));
    return float4(rgb, source.a);
}

technique ColorMatrix
{
    pass Apply
    {
        VertexShader = compile vs_3_0 TransformVertex();
        PixelShader = compile ps_3_0 TransformColor();
    }
}
