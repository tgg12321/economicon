// SPDX-License-Identifier: AGPL-3.0-only

// One record per cell of the surface, which every vertex picks by the cell number it carries. SDL's HLSL
// convention puts a vertex-stage storage buffer in the t registers of space0
// (https://wiki.libsdl.org/SDL3/SDL_CreateGPUShader; progress.md, T1). Three four-byte fields, which std430
// packs with no padding: the colour's four bytes in one word, then the height and the glow.
struct CellRecord
{
    uint Colour;
    float Height;
    float Glow;
};

StructuredBuffer<CellRecord> Cells : register(t0, space0);

// The set the surface is blended to, read by the same cell number. A draw that is not blending is bound the
// same set as both, with a fraction of zero, so there is one lit shader and not two (progress.md, T6).
StructuredBuffer<CellRecord> BlendedWith : register(t1, space0);

// A vertex shader's uniform data is the b register set in space1 (SDL_gpu.h, SDL_CreateGPUShader). It is how
// far between the two sets this draw stands, 0 at the first and 1 at the second, in x, and how many times
// brighter the cells' glow is drawn, in y.
cbuffer Blend : register(b0, space1)
{
    float4 Fraction;
};

struct Vertex
{
    float3 Position : TEXCOORD0;
    // System.Numerics row vectors. The instance matrix includes the camera.
    float4 Row0 : TEXCOORD1;
    float4 Row1 : TEXCOORD2;
    float4 Row2 : TEXCOORD3;
    float4 Row3 : TEXCOORD4;
    float4 Tint : TEXCOORD5;
    float3 Normal : TEXCOORD6;
    // The instance's own rotation from model to world, which the camera is not folded into: the shading
    // happens where the sun's direction is given, which is the world.
    float3 ToWorld0 : TEXCOORD7;
    float3 ToWorld1 : TEXCOORD8;
    float3 ToWorld2 : TEXCOORD9;
    // Which cell of the surface this vertex belongs to, and 0 on a mesh that carries no cell numbers, where
    // the engine binds one identity record for it to read.
    uint Cell : TEXCOORD10;
};

struct Corner
{
    float4 Tint : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float Glow : TEXCOORD2;
    float4 Position : SV_Position;
};

// The four bytes of an Rgba as fractions from 0 to 1, red in the lowest byte (PackedCellRecord).
float4 Unpacked(uint colour)
{
    return float4(colour & 255, (colour >> 8) & 255, (colour >> 16) & 255, (colour >> 24) & 255) / 255.0;
}

Corner main(Vertex v)
{
    // Every part of the cell's record stands between the two sets by the same fraction, so a world recorded
    // in steps moves smoothly: the colour as a colour, the height along the normal, the glow as a fraction.
    CellRecord from = Cells[v.Cell];
    CellRecord to = BlendedWith[v.Cell];
    float4 colour = lerp(Unpacked(from.Colour), Unpacked(to.Colour), Fraction.x);
    float height = lerp(from.Height, to.Height, Fraction.x);
    Corner result;

    // The cell stands out along its own normal in model units, before the instance's transform, so a planet's
    // land rises away from its centre however the planet is turned.
    float3 raised = v.Position + (v.Normal * height);
    result.Position = mul(float4(raised, 1), float4x4(v.Row0, v.Row1, v.Row2, v.Row3));
    result.Tint = v.Tint * colour;
    result.Normal = mul(v.Normal, float3x3(v.ToWorld0, v.ToWorld1, v.ToWorld2));
    result.Glow = lerp(from.Glow, to.Glow, Fraction.x) * Fraction.y;
    return result;
}
