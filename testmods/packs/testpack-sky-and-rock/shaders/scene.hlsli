// SPDX-License-Identifier: AGPL-3.0-only

#ifdef VERTEX_STAGE
#define STAGE space1
#else
#define STAGE space3
#endif

cbuffer Values : register(b0, STAGE)
{
    float4 Colours[8];
    float4 Numbers[8];
};

cbuffer Scene : register(b1, STAGE)
{
    float4 Sun;
    float4 Ambient;
    float4 ToSun;
    float3 Eye;
    float Seconds;
    float2 ViewSize;
    float2 ViewCorner;
    row_major float4x4 View;
    row_major float4x4 Projection;
    row_major float4x4 WorldToClip;
    row_major float4x4 ClipToWorld;
};

#ifdef VERTEX_STAGE
struct Vertex
{
    [[vk::location(0)]] float3 Position : TEXCOORD0;
    [[vk::location(1)]] float4 ToClip0 : TEXCOORD1;
    [[vk::location(2)]] float4 ToClip1 : TEXCOORD2;
    [[vk::location(3)]] float4 ToClip2 : TEXCOORD3;
    [[vk::location(4)]] float4 ToClip3 : TEXCOORD4;
    [[vk::location(5)]] float4 Tint : TEXCOORD5;
    [[vk::location(6)]] float2 Uv : TEXCOORD6;
    [[vk::location(7)]] float3 Normal : TEXCOORD7;
    [[vk::location(8)]] uint Cell : TEXCOORD8;
    [[vk::location(10)]] float3 ToWorld0 : TEXCOORD10;
    [[vk::location(11)]] float3 ToWorld1 : TEXCOORD11;
    [[vk::location(12)]] float3 ToWorld2 : TEXCOORD12;
    [[vk::location(13)]] float3 Place : TEXCOORD13;
};

float4 OnScreen(Vertex v, float3 position)
{
    return mul(float4(position, 1), float4x4(v.ToClip0, v.ToClip1, v.ToClip2, v.ToClip3));
}

float3 Turned(Vertex v, float3 direction)
{
    return mul(direction, float3x3(v.ToWorld0, v.ToWorld1, v.ToWorld2));
}
#endif
