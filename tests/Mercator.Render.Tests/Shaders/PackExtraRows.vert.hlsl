// SPDX-License-Identifier: AGPL-3.0-only

struct Vertex
{
    [[vk::location(0)]] float3 Position : TEXCOORD0;
    [[vk::location(1)]] float4 Row0 : TEXCOORD1;
    [[vk::location(2)]] float4 Row1 : TEXCOORD2;
    [[vk::location(3)]] float4 Row2 : TEXCOORD3;
    [[vk::location(4)]] float4 Row3 : TEXCOORD4;
    [[vk::location(9)]] float4 Extra : TEXCOORD9;
    [[vk::location(14)]] float4 Extra1 : TEXCOORD14;
    [[vk::location(15)]] float4 Extra2 : TEXCOORD15;
};

struct Corner
{
    float4 Tint : TEXCOORD0;
    float4 Position : SV_Position;
};

Corner main(Vertex v)
{
    Corner result;
    result.Position = mul(float4(v.Position, 1), float4x4(v.Row0, v.Row1, v.Row2, v.Row3));
    result.Tint = v.Extra + (v.Extra1 * (128.0 / 255)) + (v.Extra2 * float4(1, 1, 64.0 / 255, 1));
    return result;
}
