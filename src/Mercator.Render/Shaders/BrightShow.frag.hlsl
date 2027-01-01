// SPDX-License-Identifier: AGPL-3.0-only

Texture2D<float4> Scene : register(t0, space2);
SamplerState Nearest : register(s0, space2);
Texture2D<float4> Bloom : register(t1, space2);
SamplerState Linear : register(s1, space2);

cbuffer Show : register(b0, space3)
{
    float2 Corner;
    float2 Size;
    float2 Texel;
    float2 SceneTexel;
    float Exposure;
    float Strength;
};

static const float MostLight = 65000;
static const float CurveStart = 0.9;
static const float Whitening = 0.15;

// Khronos PBR Neutral without its reflection offset: a colour whose brightest channel is under CurveStart is
// untouched, and a brighter one nears white without changing hue.
float3 ToScreen(float3 light)
{
    float peak = max(light.r, max(light.g, light.b));
    if (peak < CurveStart)
    {
        return light;
    }

    float room = 1 - CurveStart;
    float shown = 1 - (room * room / (peak + room - CurveStart));
    float white = 1 - (1 / ((Whitening * (peak - shown)) + 1));
    return lerp(light * (shown / peak), shown, white);
}

float4 main(float2 across : TEXCOORD0, float4 position : SV_Position) : SV_Target0
{
    float4 scene = Scene.SampleLevel(Nearest, position.xy * SceneTexel, 0);
    float3 light = min(scene.rgb * Exposure, MostLight);
    if (Strength > 0)
    {
        float2 inside = clamp(Corner + (across * Size), Corner + 0.5, Corner + Size - 0.5);
        light += Bloom.SampleLevel(Linear, inside * Texel, 0).rgb * Strength;
    }

    return float4(ToScreen(light), scene.a);
}
