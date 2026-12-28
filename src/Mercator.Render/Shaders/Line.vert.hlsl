// SPDX-License-Identifier: AGPL-3.0-only

// One record per line segment in an instance-rate vertex buffer, the same way a frame's sprites reach the GPU
// (work/m4-render-core/progress.md, T1). SDL_gpu's Direct3D 12 backend finds vertex inputs by the semantic
// TEXCOORD and its number.
struct LineSegment
{
    // Where the segment starts and where it ends, in world units.
    float4 FromAndTo : TEXCOORD0;

    // The clip the segment is cut to, in world units: left and top, then right and bottom. It travels with
    // the segment rather than as a scissor, so a clip never splits a batch (progress.md, T3).
    float4 Clip : TEXCOORD1;

    // Half the line's width, in world units.
    float HalfWidth : TEXCOORD2;

    // The line's colour, premultiplied, each channel 0 to 1.
    float4 Tint : TEXCOORD3;
};

// A vertex shader's uniform data is the b register set in space1 (SDL_gpu.h, SDL_CreateGPUShader). It is the
// pass's camera, as the transform from world units to clip space, with the plane flat drawings stand in
// already folded into it: clip = float4(world, 0, 1) * WorldToClipSpace. It is row_major because the engine
// hands it over as a System.Numerics Matrix4x4, whose rows are its first four elements, and because the mesh
// shaders read their own matrix as rows too.
cbuffer WorldToClip : register(b0, space1)
{
    row_major float4x4 WorldToClipSpace;
};

struct Corner
{
    float2 World : TEXCOORD0;
    float4 Clip : TEXCOORD1;
    float4 Tint : TEXCOORD2;
    float4 Position : SV_Position;
};

// The four corners of a triangle strip come from the vertex's own number, as a sprite's do: (0,0), (1,0),
// (0,1), (1,1), so no corner and no index is uploaded per segment.
//
// The quad runs half a width past each end of the segment, which is what joins consecutive segments with no
// gap at any angle: the part of it from one end to half a width beyond covers the square of the line's width
// centred on that end, turned to the segment's own direction, and that square holds the disc of the line's
// width around the end. Two segments meeting at a point therefore both cover that disc, however they turn.
Corner main(LineSegment segment, uint vertex : SV_VertexID)
{
    float2 corner = float2(vertex & 1, (vertex >> 1) & 1);
    float2 from = segment.FromAndTo.xy;
    float2 to = segment.FromAndTo.zw;
    float2 run = to - from;
    float span = length(run);

    // A segment of no length is still a dot of the line's width, and dividing by its length would lose it.
    float2 direction = span > 0 ? run / span : float2(1, 0);
    float2 sideways = float2(-direction.y, direction.x);
    float reach = segment.HalfWidth;
    float2 world = from
        + (direction * lerp(-reach, span + reach, corner.x))
        + (sideways * lerp(-reach, reach, corner.y));

    Corner result;
    result.World = world;
    result.Clip = segment.Clip;
    result.Tint = segment.Tint;
    result.Position = mul(float4(world, 0.0f, 1.0f), WorldToClipSpace);
    return result;
}
