// SPDX-License-Identifier: AGPL-3.0-only

#define VERTEX_STAGE
#include "scene.hlsli"

struct Corner
{
    float4 Tint : TEXCOORD0;
    float2 Clip : TEXCOORD1;
    float4 Position : SV_Position;
};

Corner main(Vertex v)
{
    Corner corner;
    corner.Position = float4(v.Position.xy, 1, 1);
    corner.Tint = v.Tint;
    corner.Clip = v.Position.xy;
    return corner;
}
