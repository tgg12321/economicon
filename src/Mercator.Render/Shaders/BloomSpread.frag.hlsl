// SPDX-License-Identifier: AGPL-3.0-only

Texture2D<float4> Coarser : register(t0, space2);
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
    return Coarser.SampleLevel(Linear, inside * Texel, 0).rgb;
}

// Premultiplied by the coarser levels' share, so the pipeline's blending leaves the finer level the rest.
float4 main(float2 across : TEXCOORD0) : SV_Target0
{
    float2 middle = Corner + (across * Size);
    float3 sum = At(middle, float2(-0.5, -0.5)) + At(middle, float2(0.5, -0.5));
    sum += At(middle, float2(-0.5, 0.5)) + At(middle, float2(0.5, 0.5));
    return float4(sum / 4 * Share, Share);
}
