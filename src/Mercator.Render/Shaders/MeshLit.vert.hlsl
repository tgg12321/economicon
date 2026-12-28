// SPDX-License-Identifier: AGPL-3.0-only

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
};

struct Corner
{
    float4 Tint : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float4 Position : SV_Position;
};

Corner main(Vertex v)
{
    Corner result;
    result.Position = mul(float4(v.Position, 1), float4x4(v.Row0, v.Row1, v.Row2, v.Row3));
    result.Tint = v.Tint;
    result.Normal = mul(v.Normal, float3x3(v.ToWorld0, v.ToWorld1, v.ToWorld2));
    return result;
}
