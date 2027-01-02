// SPDX-License-Identifier: AGPL-3.0-only

Texture2D<float4> Bloom : register(t0, space2);
SamplerState Linear : register(s0, space2);
Texture2D<float4> Scene : register(t1, space2);
SamplerState Nearest : register(s1, space2);

#include "BrightCurve.hlsli"

float4 main(float2 across : TEXCOORD0, float4 position : SV_Position) : SV_Target0
{
    float4 scene = Scene.SampleLevel(Nearest, position.xy * SceneTexel, 0);
    float3 light = min(max(scene.rgb * Exposure, 0), MostLight);
    if (Strength > 0)
    {
        float2 inside = clamp(Corner + (across * Size), Corner + 0.5, Corner + Size - 0.5);
        light = min(light + (Bloom.SampleLevel(Linear, inside * Texel, 0).rgb * Strength), MostLight);
        light += Noise(position.xy) * Grain;
    }

    return float4(ToScreen(light), scene.a);
}
