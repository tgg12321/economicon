// SPDX-License-Identifier: AGPL-3.0-only

#define VERTEX_STAGE
#include "scene.hlsli"
#include "noise.hlsli"

#define Height Numbers[0].x
#define LumpSize Numbers[1].x

static const int Lumps = 4;
static const float Aside = 0.02;

struct Corner
{
    float4 Tint : TEXCOORD0;
    float3 Surface : TEXCOORD1;
    float3 Normal : TEXCOORD2;
    float3 World : TEXCOORD3;
    float4 Position : SV_Position;
};

float3 Raised(float3 direction)
{
    return direction * (1 + (Height * Layers(direction / LumpSize, Lumps)));
}

Corner main(Vertex v)
{
    float3 direction = normalize(v.Position);
    float3 across = normalize(cross(direction, abs(direction.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0)));
    float3 along = cross(direction, across);
    float3 raised = Raised(direction);
    float3 first = Raised(normalize(direction + (across * Aside))) - raised;
    float3 second = Raised(normalize(direction + (along * Aside))) - raised;

    Corner corner;
    corner.Position = OnScreen(v, raised);
    corner.Tint = v.Tint;
    corner.Surface = raised;
    corner.Normal = Turned(v, cross(first, second) / (Aside * Aside));
    corner.World = Turned(v, raised) + v.Place - Eye;
    return corner;
}
