// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// Which part of the world a pass draws, flat and without perspective: the world point drawn at the middle of
/// the pass's target, and how many of the target's pixels one world unit covers. Each pass of a frame is given
/// one of these (<see cref="IRenderer.UseCamera(RenderPass, in OrthographicCamera)"/>), so the interface can
/// stand still while the world pans under it.
/// </summary>
/// <param name="Position">
/// The world point drawn at the middle of the target. Moving it pans the view; the zoom turns about it, so a
/// zoom alone never drags the view towards a corner (work/m4-render-core/progress.md, T4).
/// </param>
/// <param name="Zoom">
/// How many of the target's pixels one world unit covers, above 0. Both axes take it, so a square stays
/// square on any target.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct OrthographicCamera(Vector2 Position, float Zoom)
{
    /// <summary>
    /// A camera over a target of that pixel size whose world units are the target's own pixels, counted from
    /// its left top: what the interface pass and a pixel test draw in.
    /// </summary>
    public static OrthographicCamera OverPixels(int width, int height) =>
        new(new Vector2(width / 2f, height / 2f), 1f);
}
