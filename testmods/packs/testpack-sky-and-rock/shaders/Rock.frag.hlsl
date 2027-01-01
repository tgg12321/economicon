// SPDX-License-Identifier: AGPL-3.0-only

#include "scene.hlsli"
#include "noise.hlsli"

#define Dark Colours[0].rgb
#define Pale Colours[1].rgb
#define Crack Colours[2].rgb
#define GrainSize Numbers[2].x
#define CrackWidth Numbers[3].x
#define CrackLight Numbers[4].x
#define Pulse Numbers[5].x
#define Detail int(Numbers[6].x)

static const float GrainHeight = 0.035;

// Tilts a normal by how a height changes between neighbouring pixels.
float3 Bumped(float3 normal, float3 world, float height)
{
    float3 right = ddx(world);
    float3 down = ddy(world);
    float3 first = cross(down, normal);
    float3 second = cross(normal, right);
    float area = dot(right, first);
    float3 uphill = sign(area) * ((ddx(height) * first) + (ddy(height) * second));
    return normalize((abs(area) * normal) - uphill);
}

float4 main(
    float4 tint : TEXCOORD0, float3 surface : TEXCOORD1, float3 normal : TEXCOORD2, float3 world : TEXCOORD3)
    : SV_Target0
{
    float grain = Layers(surface / GrainSize, Detail);
    float ridge = abs(Layers((surface * 1.9) + 31.7, Detail));
    float crack = 1 - smoothstep(0, CrackWidth, ridge);

    float3 facing = Bumped(normalize(normal), world, (GrainHeight * grain) - (GrainHeight * crack));
    float3 stone = lerp(Dark, Pale, saturate(0.45 + grain)) * (1 - (0.85 * crack));
    float3 light = stone * (Ambient.rgb + (Sun.rgb * saturate(dot(facing, ToSun.xyz))));

    float breath = 0.75 + (0.25 * sin((Seconds * Pulse) + (surface.y * 3)));
    light += Crack * (crack * crack * CrackLight * breath);
    return float4(light, 1) * tint;
}
