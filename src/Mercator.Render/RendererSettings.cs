// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// The engine numbers whoever creates a renderer chooses, rather than a constant inside it, so a game or a
/// mod tunes them without a new engine (goal.md, Moddability).
/// </summary>
/// <param name="FramesInFlight">
/// How many frames the GPU may have pending at once, between 1 and the 3 SDL allows. At one, the next frame
/// begins only after the previous fence signals.
/// </param>
/// <param name="SpritesPerFrame">
/// How many sprites one frame may hold. The buffers for them are made once, at this size, so a frame
/// allocates nothing; a sprite past it is refused.
/// </param>
/// <param name="UploadBytesPerFrame">
/// How many bytes of texture and mesh uploads together one frame carries to the GPU. A texture larger than this is carried
/// over as many frames as it takes, so no one frame pays for all of it, and the renderer reserves this much staging
/// memory per frame in flight plus one more block for the upload thread. At least one row of the largest texture it allows
/// (<see cref="IRenderer.MaxTargetSize"/> pixels of 4 bytes), so every texture's rows fit.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct RendererSettings(int FramesInFlight, int SpritesPerFrame, int UploadBytesPerFrame)
{
    /// <summary>Requested samples per scene pixel. Choose 1, 2, 4 (default) or 8.</summary>
    public int SamplesPerPixel { get; init; } = 4;

    /// <summary>Maximum scene mesh instances per frame. Default covers the engine's 10,000-instance workload.</summary>
    public int MeshInstancesPerFrame { get; init; } = 10_000;

    /// <summary>
    /// How many line segments one frame may hold (<see cref="IRenderer.DrawLine"/>). The buffers for them are
    /// made once, at this size, so a frame allocates nothing; a segment past it is refused. The default
    /// covers 16 series reduced to two points a pixel column across a 1920-pixel plot, which is the chart
    /// load the engine's frame budget is stated at, with room over.
    /// </summary>
    public int LineSegmentsPerFrame { get; init; } = DefaultLineSegmentsPerFrame;

    /// <summary>One frame in flight, the fewest a renderer runs: the frame thread waits for every frame.</summary>
    public const int FewestFramesInFlight = 1;

    /// <summary>Three frames in flight, the most SDL allows a renderer to run.</summary>
    public const int MostFramesInFlight = 3;

    /// <summary>
    /// Two: SDL's own default, and the fastest and steadiest of the three at 100,000 moving sprites (median
    /// 1.04 ms, against 1.40 at one frame in flight and 1.04 at three, whose spread widened)
    /// (work/m4-render-core/progress.md, T1).
    /// </summary>
    public const int DefaultFramesInFlight = 2;

    /// <summary>
    /// 100,000, the sprite load the engine's own frame budget is stated at (goal.md, Performance), which
    /// costs 4 MB of staging and 4 MB of GPU memory.
    /// </summary>
    public const int DefaultSpritesPerFrame = 100_000;

    /// <summary>
    /// 65,536 line segments, which costs 2.6 MB of staging and 2.6 MB of GPU memory.
    /// </summary>
    public const int DefaultLineSegmentsPerFrame = 65_536;

    /// <summary>
    /// 2 MB, measured to cost a frame of the engine's own sprite load about a twentieth of its budget
    /// (work/m4-render-core/progress.md, T7). The largest texture the renderer allows is carried in 32
    /// frames at this rate.
    /// </summary>
    public const int DefaultUploadBytesPerFrame = 2 * 1024 * 1024;
}
