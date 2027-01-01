// SPDX-License-Identifier: AGPL-3.0-only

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
