// SPDX-License-Identifier: AGPL-3.0-only

Texture2D<float4> Bloom : register(t0, space2);
SamplerState Linear : register(s0, space2);

#include "BrightCurve.hlsli"

// Blended as a minimum, so every sample keeps the part of its light that the tone curve leaves as it is.
float4 main(float2 across : TEXCOORD0, float4 position : SV_Position) : SV_Target0
{
    return float4(Cap(Glow(Bloom, Linear, across, position.xy)) / Exposure, MostLight);
}
