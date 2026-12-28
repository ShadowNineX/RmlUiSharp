float4x4 Projection;
float4 UvLimits;
float2 Offset;
float4 Weights;
float4 ShadowColor;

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

float4 SampleWithinBounds(float2 texCoord)
{
    // Sample positions on the last texel's center can differ by a rounding unit after interpolation.
    float2 valid = step(UvLimits.xy - 0.000001, texCoord) * step(texCoord, UvLimits.zw + 0.000001);
    return tex2D(SourceSampler, texCoord) * valid.x * valid.y;
}

float4 ApplyGaussian(float2 texCoord : TEXCOORD0) : COLOR0
{
    float4 sum = SampleWithinBounds(texCoord) * Weights.x;
    [unroll]
    for (int i = 1; i <= 3; ++i)
    {
        float2 distance = Offset * i;
        sum += (SampleWithinBounds(texCoord + distance) + SampleWithinBounds(texCoord - distance)) * Weights[i];
    }
    return sum;
}

float4 ApplyShadow(float2 texCoord : TEXCOORD0) : COLOR0
{
    return ShadowColor * SampleWithinBounds(texCoord + Offset).a;
}

technique Gaussian
{
    pass Apply
    {
        VertexShader = compile vs_3_0 TransformVertex();
        PixelShader = compile ps_3_0 ApplyGaussian();
    }
}

technique Shadow
{
    pass Apply
    {
        VertexShader = compile vs_3_0 TransformVertex();
        PixelShader = compile ps_3_0 ApplyShadow();
    }
}
