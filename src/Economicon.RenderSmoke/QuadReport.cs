// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.RenderSmoke;

/// <summary>
/// What the run found of the textured quad: a texture made from pixels in code, drawn in the middle of the
/// target by the engine's first shader pair, frame after frame. The pixel checks are of the loop's last frame.
/// </summary>
public sealed record QuadReport(
    int TextureWidth,
    int TextureHeight,
    IReadOnlyList<PixelCheck> PixelChecks,
    double AllocatedBytesPerFrame,
    FrameTiming FrameTiming);
