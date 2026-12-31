// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>
    /// The name of the scene that draws the sample's own composition and all three load shapes in the same
    /// frame: 100,000 moving sprites, 10,000 changing mesh instances and 20,000 glyphs over the figures the
    /// sample's session published (work/m4-frame-bench/goal.md, <c>frame-load</c>).
    /// </summary>
    public const string FrameLoadName = $"{Name}:frame-load";

    // The epic's budget for the combined frame: a 99th percentile of the 6.9 ms frame a game at 144 fps has
    // and no frame over twice it (goal.md, *Performance*). The row states no median of its own, and a median
    // above the 99th percentile is impossible, so the median is held to the same 6.9 ms: it never binds
    // where the 99th percentile already does, and nothing here is looser than the epic's own numbers. A
    // budget may be tightened from evidence and never loosened.
    private static readonly TickBudget FrameLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private FrameLoad? _frameLoad;

    // The textures the measured frames load, generated once for the suite and read by every pass: writing
    // them before any scene exists keeps them out of the frames, and the two passes a byte count may take
    // read the same files (EngineSuite.ArtLoad has the same handshake and the same reason).
    private GeneratedArt? _frameLoadArt;

    /// <summary>
    /// The sample's startup variant the measured scene composes: its base packs alone. Both variants run
    /// through the same composition, and which one a pass took is in its report
    /// (<see cref="FrameLoad.Variant"/>).
    /// </summary>
    public const bool FrameLoadIsModded = false;

    private BenchmarkScenario FrameLoadScenario() =>
        new(FrameLoadName, FrameLoad.Warmup, FrameLoad.Measured, FrameLoadBudget,
            time =>
            {
                ReleaseTheLatestPass();
                var art = _frameLoadArt ??=
                    new GeneratedArt(EngineSuite.ArtLoadTextures, EngineSuite.ArtLoadTextureSide);
                _frameLoad = new FrameLoad(
                    FrameLoadIsModded,
                    FrameLoad.SceneSprites,
                    FrameLoad.SceneWidth,
                    FrameLoad.SceneHeight,
                    FrameLoadBuffers.For(
                        FrameLoad.SceneSprites,
                        EngineSuite.ArtLoadTextures,
                        FrameLoad.SceneWidth,
                        FrameLoad.SceneHeight) with
                    {
                        FramesInFlight = FramesInFlight,
                    },
                    art);
                return _frameLoad.Start(time);
            })
        {
            // The variant, the packs, every buffer the frame reserved, the whole inventory as one frame held
            // it and what the measured window loaded (goal.md, *Visibility*).
            LastTickJson = () => _frameLoad!.Report(),

            // The nightly's shorter window goes on until its art has arrived, never past the scene's own.
            MoreMeasuredTicksNeeded = () => _frameLoad!.MoreFramesNeeded,
            MostMeasuredTicks = FrameLoad.Measured,
            Faults = () => _frameLoad!.Faults(),

            // The backend, the frame's size and the queue depth are the shape its baseline is stored under:
            // --frames-in-flight changes what a frame costs without changing this row's name, so the depth is
            // part of the identity and not only of the report (progress.md, T8).
            MeasuredUnder = () => _frameLoad!.MeasuredUnder(),

            // The one scene the goal asks the owner to look at by eye: the whole inventory in one frame
            // (goal.md, "Open a saved combined-scene picture").
            SavePicture = path => (_frameLoad ?? throw new InvalidOperationException(
                "No combined frame.")).SavePicture(path),

            // The frames load a hundred textures, read a font and refill the glyph atlas while they draw, so
            // the threads that do that work allocate by definition and their bytes are reported and judged by
            // no rule. The frame thread is judged all the same, at zero bytes, which is what this row exists
            // to prove (goal.md, "Loading and refill remain inside the measured proof").
            MayAllocate = true,
            TickThreadMustAllocateNothing = true,
            AllocatedOnOtherThreads = () => _frameLoad?.BytesTheLoadingThreadsAllocated ?? 0,
        };
}
