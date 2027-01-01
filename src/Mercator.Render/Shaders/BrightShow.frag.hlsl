// SPDX-License-Identifier: AGPL-3.0-only

Texture2D<float4> Scene : register(t0, space2);
SamplerState Nearest : register(s0, space2);
Texture2D<float4> Bloom : register(t1, space2);
SamplerState Linear : register(s1, space2);

cbuffer Show : register(b0, space3)
{
    float2 Corner;
    float2 Size;
    float2 Texel;
    float2 SceneTexel;
    float Exposure;
    float Strength;
};

static const float MostLight = 65000;
static const float CurveStart = 0.9;
static const float Whitening = 0.15;

// Under half a step of an 8-bit channel either way, so a colour that stood on a step stays on it.
static const float Grain = 0.8 / 255;

// Jimenez's interleaved gradient noise, from -0.5 to 0.5.
float Noise(float2 pixel)
{
    return frac(52.9829189 * frac(dot(floor(pixel), float2(0.06711056, 0.00583715)))) - 0.5;
}

// Khronos PBR Neutral without its reflection offset: a colour whose brightest channel is under CurveStart is
// untouched, and a brighter one nears white without changing hue.
float3 ToScreen(float3 light)
{
    float peak = max(light.r, max(light.g, light.b));
    if (peak < CurveStart)
    {
        return light;
    }

    float room = 1 - CurveStart;
    float shown = 1 - (room * room / (peak + room - CurveStart));
    float white = 1 - (1 / ((Whitening * (peak - shown)) + 1));
    return lerp(light * (shown / peak), shown, white);
}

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
