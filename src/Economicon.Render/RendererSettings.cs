// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// The engine numbers whoever creates a renderer chooses, rather than a constant inside it, so a game or a
/// mod tunes them without a new engine (goal.md, Moddability). Later work adds the per-frame upload limit
/// and the batch buffer sizes here.
/// </summary>
/// <param name="FramesInFlight">
/// How many frames the GPU may have pending at once, between 1 and the 3 SDL allows. One makes every frame's
/// finish stamp the GPU's own, which a test wanting an exact per-frame number uses.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct RendererSettings(int FramesInFlight)
{
    /// <summary>
    /// Two: SDL's own default, and the fastest and steadiest of the three at 100,000 moving sprites (median
    /// 1.04 ms, against 1.40 at one frame in flight and 1.04 at three, whose spread widened)
    /// (work/m4-render-core/progress.md, T1).
    /// </summary>
    public const int DefaultFramesInFlight = 2;
}
