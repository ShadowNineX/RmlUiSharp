// Gradient math adapted from RmlUi 6.3 Backends/RmlUi_Renderer_GL3.cpp.
// "Creation" by Danilo Guanabara, adapted from the RmlUi 6.3 GL3 backend.
// Copyright (c) 2008-2010 CodePoint Ltd, Shift Technology Ltd and contributors; MIT license.

#include "RmlUiProfiles.fxh"

float4x4 Projection;
float GradientKind;
float4 GradientCoordinates; // origin.xy, vector.xy
float2 RepeatRange; // first position, period, with zero disabling repetition
float4 StopPositions[4];
float4 StopColors[16];
float2 CreationInfo; // elapsed seconds, width / height

struct VertexOutput
{
    float4 Color : COLOR0;
    float2 TexCoord : TEXCOORD0;
    float4 Position : POSITION_OUT;
};

VertexOutput TransformVertex(float4 position : POSITION0, float4 color : COLOR0, float2 texCoord : TEXCOORD0)
{
    VertexOutput output;
    output.Position = mul(position, Projection);
    output.Color = color;
    output.TexCoord = texCoord;
    return output;
}

float4 ApplyGradient(float4 color : COLOR0, float2 texCoord : TEXCOORD0) : COLOR_OUT
{
    float2 distance = texCoord - GradientCoordinates.xy;
    float2 axis = GradientCoordinates.zw;
    float t;
    if (GradientKind == 0)
    {
        float squaredLength = dot(axis, axis);
        t = squaredLength > 0 ? dot(axis, distance) / squaredLength : 0;
    }
    else if (GradientKind == 1)
    {
        t = length(axis * distance);
    }
    else
    {
        float2 rotated = float2(dot(axis, distance), dot(float2(-axis.y, axis.x), distance));
        t = 0.5;
        if (any(rotated != 0))
            t += atan2(-rotated.x, rotated.y) / (2 * 3.141592653589793);
    }

    if (RepeatRange.y > 0)
        t = RepeatRange.x + frac((t - RepeatRange.x) / RepeatRange.y) * RepeatRange.y;

    float4 result = StopColors[0];
    [unroll]
    for (int i = 1; i < 16; ++i)
    {
        float a = StopPositions[(i - 1) / 4][(i - 1) % 4];
        float b = StopPositions[i / 4][i % 4];
        float amount = a < b ? smoothstep(a, b, t) : step(b, t);
        result = lerp(result, StopColors[i], amount);
    }
    return color * result;
}

float4 ApplyCreation(float4 color : COLOR0, float2 texCoord : TEXCOORD0) : COLOR_OUT
{
    float2 center = (texCoord - 0.5) * float2(CreationInfo.y, 1);
    float radius = max(length(center), 0.000001);
    float3 result;
    [unroll]
    for (int i = 0; i < 3; ++i)
    {
        float time = CreationInfo.x + i * 0.07;
        float2 uv = texCoord + center / radius * (sin(time) + 1) * abs(sin(radius * 9 - time - time));
        result[i] = 0.01 / max(length(frac(uv) - 0.5), 0.000001);
    }
    return float4(result / radius, color.a);
}

technique Gradient
{
    pass Apply
    {
        VertexShader = compile VS_PROFILE TransformVertex();
        PixelShader = compile PS_PROFILE ApplyGradient();
    }
}

technique Creation
{
    pass Apply
    {
        VertexShader = compile VS_PROFILE TransformVertex();
        PixelShader = compile PS_PROFILE ApplyCreation();
    }
}
