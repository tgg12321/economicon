// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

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
                _frameLoad = new FrameLoad(
                    FrameLoadIsModded,
                    FrameLoad.SceneSprites,
                    FrameLoad.SceneWidth,
                    FrameLoad.SceneHeight,
                    FrameLoadBuffers.For(
                        FrameLoad.SceneSprites, FrameLoad.SceneWidth, FrameLoad.SceneHeight) with
                    {
                        FramesInFlight = FramesInFlight,
                    });
                return _frameLoad.Start(time);
            })
        {
            // The variant, the packs, every buffer the frame reserved and the whole inventory as one frame
            // held it (goal.md, *Visibility*).
            LastTickJson = () => _frameLoad!.Report(),
            Faults = () => _frameLoad!.Faults(),
        };
}
