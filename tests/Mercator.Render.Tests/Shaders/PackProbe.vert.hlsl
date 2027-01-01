// SPDX-License-Identifier: AGPL-3.0-only

struct Vertex
{
    [[vk::location(0)]] float3 Position : TEXCOORD0;
    [[vk::location(1)]] float4 Row0 : TEXCOORD1;
    [[vk::location(2)]] float4 Row1 : TEXCOORD2;
    [[vk::location(3)]] float4 Row2 : TEXCOORD3;
    [[vk::location(4)]] float4 Row3 : TEXCOORD4;
    [[vk::location(5)]] float4 Tint : TEXCOORD5;
    [[vk::location(6)]] float2 Uv : TEXCOORD6;
    [[vk::location(10)]] float3 World0 : TEXCOORD10;
    [[vk::location(11)]] float3 World1 : TEXCOORD11;
    [[vk::location(12)]] float3 World2 : TEXCOORD12;
    [[vk::location(13)]] float3 Place : TEXCOORD13;
};

struct Corner
{
    float4 Tint : TEXCOORD0;
    float2 Uv : TEXCOORD1;
    float2 Clip : TEXCOORD2;
    float3 World : TEXCOORD3;
    float4 Position : SV_Position;
};

Corner main(Vertex v)
{
    Corner result;
    result.Position = mul(float4(v.Position, 1), float4x4(v.Row0, v.Row1, v.Row2, v.Row3));
    result.Tint = v.Tint;
    result.Uv = v.Uv;
    result.Clip = result.Position.xy / result.Position.w;
    result.World = (v.Position.x * v.World0) + (v.Position.y * v.World1) + (v.Position.z * v.World2) + v.Place;
    return result;
}
