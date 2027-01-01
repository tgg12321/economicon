// SPDX-License-Identifier: AGPL-3.0-only

Texture2D<float4> Scene : register(t0, space2);
SamplerState Linear : register(s0, space2);

cbuffer Pick : register(b0, space3)
{
    float2 Corner;
    float2 Size;
    float2 Texel;
    float Exposure;
    float Threshold;
    float Shrink;
};

static const float MostLight = 65000;

float3 Over(float2 middle, float2 towards)
{
    float2 inside = clamp(middle + (towards * Shrink / 4), Corner + 0.5, Corner + Size - 0.5);
    // A shader of a pack may return no number at all, which the smaller of two would turn into the most light.
    float3 light = min(max(Scene.SampleLevel(Linear, inside * Texel, 0).rgb * Exposure, 0), MostLight);
    float peak = max(light.r, max(light.g, light.b));
    return light * (max(peak - Threshold, 0) / max(peak, 0.0001));
}

// The mean of Shrink by Shrink pixels in four samples, each cut by the threshold first: single pixels at a Shrink
// of 2, the means of four at 4.
float4 main(float2 across : TEXCOORD0) : SV_Target0
{
    float2 middle = floor(Corner + (across * Size) + 0.5);
    float3 sum = Over(middle, float2(-1, -1)) + Over(middle, float2(1, -1));
    sum += Over(middle, float2(-1, 1)) + Over(middle, float2(1, 1));
    return float4(sum / 4, 1);
}
