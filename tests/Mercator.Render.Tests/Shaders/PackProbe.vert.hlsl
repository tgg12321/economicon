// SPDX-License-Identifier: AGPL-3.0-only

struct Vertex
{
    float3 Position : TEXCOORD0;
    float4 Row0 : TEXCOORD1;
    float4 Row1 : TEXCOORD2;
    float4 Row2 : TEXCOORD3;
    float4 Row3 : TEXCOORD4;
    float4 Tint : TEXCOORD5;
    float2 Uv : TEXCOORD6;
};

struct Corner
{
    float4 Tint : TEXCOORD0;
    float2 Uv : TEXCOORD1;
    float2 Clip : TEXCOORD2;
    float4 Position : SV_Position;
};

Corner main(Vertex v)
{
    Corner result;
    result.Position = mul(float4(v.Position, 1), float4x4(v.Row0, v.Row1, v.Row2, v.Row3));
    result.Tint = v.Tint;
    result.Uv = v.Uv;
    result.Clip = result.Position.xy / result.Position.w;
    return result;
}
