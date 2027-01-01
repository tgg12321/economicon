// SPDX-License-Identifier: AGPL-3.0-only

cbuffer Values : register(b0, space3)
{
    float4 Colours[8];
    float4 Numbers[8];
};

cbuffer Scene : register(b1, space3)
{
    float4 Sun;
    float4 Ambient;
    float4 ToTheSun;
    float4 EyeAndSeconds;
    float4 Target;
    row_major float4x4 View;
    row_major float4x4 Projection;
    row_major float4x4 WorldToClip;
    row_major float4x4 ClipToWorld;
};

static const int Plain = 0;
static const int NotANumber = 1;
static const int Ray = 2;
static const int Time = 3;
static const int World = 4;
static const int Light = 5;

float3 Along(float2 clip, float depth)
{
    float4 seen = mul(float4(clip, depth, 1), ClipToWorld);
    return seen.xyz / seen.w;
}

float4 main(float4 tint : TEXCOORD0, float2 uv : TEXCOORD1, float2 clip : TEXCOORD2, float3 world : TEXCOORD3) : SV_Target0
{
    int shown = (int)Numbers[0].x;
    float strength = Numbers[1].x;
    if (shown == NotANumber)
    {
        return float4(sqrt(-1 - abs(uv.xxx)), 1);
    }

    if (shown == Ray)
    {
        return float4(0.5 + (0.5 * normalize(Along(clip, 0.5) - Along(clip, 0))), 1);
    }

    if (shown == Time)
    {
        return float4(EyeAndSeconds.www, 1);
    }

    if (shown == World)
    {
        return float4(world * strength, 1);
    }

    if (shown == Light)
    {
        return Sun * tint;
    }

    return float4(Colours[0].rgb * strength, Colours[0].a) * tint;
}
