// SPDX-License-Identifier: AGPL-3.0-only

// The line's colour, over the part of its quad inside the clip the segment carries. A line is not an
// axis-aligned rectangle, so its quad cannot be cut the way a sprite's is (SpriteInstance.CutTo): the cut
// happens here, where a pixel outside the clip is dropped and no pixel outside it is written (progress.md, T3).
//
// The tint is premultiplied, as every colour here is, so the pipeline's blending
// (source + destination * (1 - source alpha)) composes it right (work/m4-render-core/progress.md, T3).
float4 main(float2 world : TEXCOORD0, float4 clipRectangle : TEXCOORD1, float4 tint : TEXCOORD2) : SV_Target0
{
    clip(float4(
        world.x - clipRectangle.x,
        world.y - clipRectangle.y,
        clipRectangle.z - world.x,
        clipRectangle.w - world.y));
    return tint;
}
