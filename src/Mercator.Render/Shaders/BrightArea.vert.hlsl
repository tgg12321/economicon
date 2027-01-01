// SPDX-License-Identifier: AGPL-3.0-only

struct Corner
{
    float2 Across : TEXCOORD0;
    float4 Position : SV_Position;
};

// A strip over the whole viewport, with Across running from its left top corner to its right bottom one.
Corner main(uint vertex : SV_VertexID)
{
    Corner result;
    result.Across = float2(vertex & 1, (vertex >> 1) & 1);
    result.Position = float4((result.Across.x * 2) - 1, 1 - (result.Across.y * 2), 0, 1);
    return result;
}
