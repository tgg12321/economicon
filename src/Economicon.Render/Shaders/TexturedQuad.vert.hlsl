// SPDX-License-Identifier: AGPL-3.0-only

// SDL_gpu's Direct3D 12 backend finds vertex inputs by the semantic TEXCOORD and their number.
struct Vertex
{
    float2 Position : TEXCOORD0;
    float2 TexCoord : TEXCOORD1;
};

struct Corner
{
    float2 TexCoord : TEXCOORD0;
    float4 Position : SV_Position;
};

// The quad's corners arrive already in clip space: the spike has no camera.
Corner main(Vertex vertex)
{
    Corner corner;
    corner.TexCoord = vertex.TexCoord;
    corner.Position = float4(vertex.Position, 0.0f, 1.0f);
    return corner;
}
