// SPDX-License-Identifier: AGPL-3.0-only

Texture2D<float4> Scene : register(t0, space2);
SamplerState Nearest : register(s0, space2);

cbuffer Pick : register(b0, space3)
{
    float2 Corner;
    float2 Size;
    float2 Texel;
    float Exposure;
    float Threshold;
    int Shrink;
};

static const float MostLight = 65000;

// The mean of Shrink by Shrink pixels, each cut by the threshold first so that a single bright pixel still glows.
float4 main(float2 across : TEXCOORD0) : SV_Target0
{
    float2 middle = floor(Corner + (across * Size) + 0.5);
    float3 over = 0;
    for (int y = 0; y < Shrink; y++)
    {
        for (int x = 0; x < Shrink; x++)
        {
            float2 pixel = clamp(middle - (Shrink / 2) + float2(x, y), Corner, Corner + Size - 1);
            float3 light = min(Scene.SampleLevel(Nearest, (pixel + 0.5) * Texel, 0).rgb * Exposure, MostLight);
            float peak = max(light.r, max(light.g, light.b));
            over += light * (max(peak - Threshold, 0) / max(peak, 0.0001));
        }
    }

    return float4(over / (Shrink * Shrink), 1);
}
