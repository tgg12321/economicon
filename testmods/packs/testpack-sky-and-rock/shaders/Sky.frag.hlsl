// SPDX-License-Identifier: AGPL-3.0-only

#include "scene.hlsli"
#include "noise.hlsli"

#define Deep Colours[0].rgb
#define Horizon Colours[1].rgb
#define Cloud Colours[2].rgb
#define Grid Colours[3].rgb
#define StarLight Numbers[0].x
#define Clear Numbers[1].x
#define CloudSize Numbers[2].x
#define Drift Numbers[3].x
#define GridLight Numbers[4].x
#define GridCells Numbers[5].x
#define Detail int(Numbers[6].x)

static const int StarLayers = 3;

// The stars of a layer sit in cells of space. Each is moved onto the sphere the cells are cut by.
float3 Stars(float3 ray, float pixel)
{
    float3 light = 0;
    float cells = 16;
    for (int layer = 0; layer < StarLayers; layer++)
    {
        float3 at = ray * cells;
        float3 cell = floor(at);
        float3 random = Random(int3(cell) + (layer * 1013));
        float3 star = normalize(cell + 0.2 + (0.6 * random)) * cells;
        float size = max(0.0011, 1.2 * pixel) * cells;
        float near = saturate(1 - (length(at - star) / size));
        float bright = pow(frac(random.x * 61.7), 6);
        light += near * near * bright * lerp(float3(1, 0.75, 0.55), float3(0.65, 0.8, 1), random.z);
        cells *= 2.3;
    }

    return light;
}

// How far a point is from the nearest edge of a honeycomb whose cells are 1 across.
float ToHexagonEdge(float2 at)
{
    const float2 Step = float2(1, 1.7320508);
    float2 even = at - (Step * round(at / Step));
    float2 odd = at - (Step * (floor(at / Step) + 0.5));
    float2 within = abs(dot(even, even) < dot(odd, odd) ? even : odd);
    return 0.5 - max(within.x, dot(within, float2(0.5, 0.8660254)));
}

float4 main(float4 tint : TEXCOORD0, float2 clip : TEXCOORD1) : SV_Target0
{
    float4 far = mul(float4(clip, 0.5, 1), ClipToWorld);
    float3 ray = normalize(far.xyz / far.w);
    float pixel = 2 / (Projection[1][1] * ViewSize.y);

    float density = Layers((ray / CloudSize) + (Seconds * Drift * float3(1, 0.2, 0)), Detail);
    float cover = smoothstep(Clear, Clear + 0.25, density);
    float beside = smoothstep(Clear - 0.1, Clear + 0.02, density) * (1 - cover);

    float3 light = lerp(Deep, Horizon, pow(1 - abs(ray.y), 4));
    if (cover < 1)
    {
        light += Stars(ray, pixel) * StarLight * (1 - cover);
    }

    light = lerp(light, Cloud * (0.4 + (2.5 * max(density, 0))), cover);

    // The sphere laid flat from its lowest point, where the cells would shrink to nothing.
    float scale = GridCells / max(1 + ray.y, 0.1);
    float edge = 1 - smoothstep(0.012, 0.012 + (pixel * scale), ToHexagonEdge(ray.xz * scale));
    light += Grid * (GridLight * edge * beside * smoothstep(-0.8, -0.5, ray.y));
    return float4(light, 1) * tint;
}
