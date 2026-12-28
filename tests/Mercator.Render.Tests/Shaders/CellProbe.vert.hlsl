// SPDX-License-Identifier: AGPL-3.0-only

// The goal's first risk, on its own: a vertex shader reading one record per cell, picked by a cell number the
// vertex carries. SDL's HLSL convention puts a vertex-stage storage buffer in the t registers of space0
// (https://wiki.libsdl.org/SDL3/SDL_CreateGPUShader).
StructuredBuffer<float4> Cells : register(t0, space0);

struct Vertex
{
    float2 Position : TEXCOORD0;
    uint Cell : TEXCOORD1;
};

struct Corner
{
    float4 Colour : TEXCOORD0;
    float4 Position : SV_Position;
};

Corner main(Vertex v)
{
    Corner result;
    result.Position = float4(v.Position, 0, 1);
    result.Colour = Cells[v.Cell];
    return result;
}
