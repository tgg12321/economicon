// SPDX-License-Identifier: AGPL-3.0-only

// One record per sprite in an instance-rate vertex buffer, which is how a frame's sprite data reaches the GPU
// (work/m4-render-core/progress.md, T1). SDL_gpu's Direct3D 12 backend finds vertex inputs by the semantic
// TEXCOORD and its number.
struct SpriteInstance
{
    // Left and top, then width and height, in world units.
    float4 PositionAndSize : TEXCOORD0;

    // The sub-rectangle of the texture: left top, then right bottom, each 0 to 1.
    float4 TexCoordRectangle : TEXCOORD1;

    // The tint, premultiplied, each channel 0 to 1.
    float4 Tint : TEXCOORD2;
};

// A vertex shader's uniform data is the b register set in space1 (SDL_gpu.h, SDL_CreateGPUShader). It is the
// pass's camera, as the transform from world units to clip space: clip = world * xy + zw.
cbuffer WorldToClip : register(b0, space1)
{
    float4 WorldToClipSpace;
};

struct Corner
{
    float2 TexCoord : TEXCOORD0;
    float4 Tint : TEXCOORD1;
    float4 Position : SV_Position;
};

// The four corners of a triangle strip come from the vertex's own number: (0,0), (1,0), (0,1), (1,1), so no
// corner and no index is uploaded per sprite.
Corner main(SpriteInstance sprite, uint vertex : SV_VertexID)
{
    float2 corner = float2(vertex & 1, (vertex >> 1) & 1);
    float2 world = sprite.PositionAndSize.xy + (corner * sprite.PositionAndSize.zw);

    Corner result;
    result.TexCoord = lerp(sprite.TexCoordRectangle.xy, sprite.TexCoordRectangle.zw, corner);
    result.Tint = sprite.Tint;
    result.Position = float4((world * WorldToClipSpace.xy) + WorldToClipSpace.zw, 0.0f, 1.0f);
    return result;
}
