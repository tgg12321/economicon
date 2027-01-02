// SPDX-License-Identifier: AGPL-3.0-only

Texture2D<float4> Bloom : register(t0, space2);
SamplerState Linear : register(s0, space2);
Texture2DMS<float4> Scene : register(t1, space2);
SamplerState Nearest : register(s1, space2);

#include "BrightCurve.hlsli"

float4 Shown(float4 scene, float3 glow)
{
    return float4(ToScreen(min(max(scene.rgb * Exposure, 0) + glow, MostLight)), scene.a);
}

float4 main(float2 across : TEXCOORD0, float4 position : SV_Position) : SV_Target0
{
    float3 glow = 0;
    if (Strength > 0)
    {
        float2 inside = clamp(Corner + (across * Size), Corner + 0.5, Corner + Size - 0.5);
        glow = Bloom.SampleLevel(Linear, inside * Texel, 0).rgb * Strength + Noise(position.xy) * Grain;
    }

    uint width, height, count;
    Scene.GetDimensions(width, height, count);
    float4 last = Scene.Load(int2(position.xy), 0);
    float4 shown = Shown(last, glow);
    float4 sum = shown;
    for (uint i = 1; i < count; ++i)
    {
        float4 scene = Scene.Load(int2(position.xy), i);
        [branch]
        if (any(scene != last))
        {
            last = scene;
            shown = Shown(scene, glow);
        }

        sum += shown;
    }

    return sum / count;
}
