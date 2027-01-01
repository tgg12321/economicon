// SPDX-License-Identifier: AGPL-3.0-only

Texture2D<float4> Finer : register(t0, space2);
SamplerState Linear : register(s0, space2);

cbuffer Area : register(b0, space3)
{
    float2 Corner;
    float2 Size;
    float2 Texel;
    float Share;
};

float3 At(float2 middle, float2 offset)
{
    float2 inside = clamp(middle + offset, Corner + 0.5, Corner + Size - 0.5);
    return Finer.SampleLevel(Linear, inside * Texel, 0).rgb;
}

// Dual filtering's downsample: a 4 by 4 footprint in five bilinear samples.
float4 main(float2 across : TEXCOORD0) : SV_Target0
{
    float2 middle = Corner + (across * Size);
    float3 sum = At(middle, 0) * 4;
    sum += At(middle, float2(-1, -1)) + At(middle, float2(1, -1));
    sum += At(middle, float2(-1, 1)) + At(middle, float2(1, 1));
    return float4(sum / 8, 1);
}
