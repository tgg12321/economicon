// SPDX-License-Identifier: AGPL-3.0-only

Texture2D<float4> Bloom : register(t0, space2);
SamplerState Linear : register(s0, space2);
Texture2DMS<float4> Scene : register(t1, space2);

#include "BrightCurve.hlsli"

float4 main(float2 across : TEXCOORD0, float4 position : SV_Position) : SV_Target0
{
    float3 glow = Glow(Bloom, Linear, across, position.xy);
    uint width, height, count;
    Scene.GetDimensions(width, height, count);
    float4 sum = 0;
    for (uint i = 0; i < count; ++i)
    {
        float4 scene = Scene.Load(int2(position.xy), i);
        float3 light = min(max(scene.rgb * Exposure, 0) + glow, MostLight);
        sum += float4(ToScreen(light), scene.a);
    }

    return sum / count;
}
