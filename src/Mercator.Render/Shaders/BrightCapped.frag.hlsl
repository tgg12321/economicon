// SPDX-License-Identifier: AGPL-3.0-only

Texture2D<float4> Bloom : register(t0, space2);
SamplerState Linear : register(s0, space2);
Texture2D<float4> Scene : register(t1, space2);
SamplerState SceneNearest : register(s1, space2);
Texture2D<float4> Capped : register(t2, space2);
SamplerState CappedNearest : register(s2, space2);

#include "BrightCurve.hlsli"

static const float Rounding = 0.02;
static const float Least = 0.004;

// The samples' mean after the tone curve, without reading a sample. A pixel is taken for two surfaces, one above the
// cap and a dark one below it: how much of the cap is left says how many samples the bright one covers, and what the
// cap took says how bright it is.
float4 main(float2 across : TEXCOORD0, float4 position : SV_Position) : SV_Target0
{
    float2 here = position.xy * SceneTexel;
    float3 glow = min(Glow(Bloom, Linear, across, position.xy), MostLight);
    float4 scene = Scene.SampleLevel(SceneNearest, here, 0);
    float3 light = min(max(scene.rgb * Exposure, 0), MostLight);
    float3 capped = min(Capped.SampleLevel(CappedNearest, here, 0).rgb * Exposure, light);
    float3 cap = Cap(glow);

    float3 taken = light - capped;
    float3 left = select(min(taken, cap) > Least, capped / max(cap, Least), 1);
    float above = clamp(floor((min(left.r, min(left.g, left.b)) * Samples) + Rounding), 1, Samples) / Samples;
    float3 start = min(capped / above, cap);
    float3 surface = start + (taken / above);
    float3 behind = max(capped - (start * above), 0) / max(1 - above, 1 / Samples);
    float3 shown = lerp(ToScreen(behind + glow), ToScreen(min(surface + glow, MostLight)), above);
    return float4(shown, scene.a);
}
