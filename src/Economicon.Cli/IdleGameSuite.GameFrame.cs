// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The idle game's drawn scenario, <c>idle:game-frame</c>: the game's own screens over the thousand workshops
/// the epic calls a normal game, drawn at 2560x1440 and judged against design section 9's frame. It belongs to
/// the game's suite and not to the engine's presentation one for the reason the suite itself exists: a game's
/// scenes are not the engine's, and whoever times the game asks for the game. A game in a repository of its
/// own declares a drawn scene exactly like this and hands it to <c>econ bench</c> the same way
/// (<see cref="Program.Run(string[], TextWriter, TextWriter, TimeProvider, Func{BenchmarkHost}, ReadOnlySpan{BenchmarkScenario})"/>).
/// </summary>
public sealed partial class IdleGameSuite
{
    /// <summary>The drawn scenario's full name, which <c>econ bench</c> reports it under.</summary>
    public const string GameFrameName = $"{Name}:game-frame";

    // Design section 9's frame, which is the epic's budget for every drawn scene: a game at 144 frames a
    // second has 6.9 ms, and no frame may take over twice it (work/m7-sample-game/goal.md, *Performance*).
    // The row states no median of its own, and a median above the 99th percentile is impossible, so the
    // median is held to the same 6.9 ms: it never binds where the 99th percentile already does, and nothing
    // here is looser than the design's own numbers, which the combined frame's row states the same way
    // (PresentationSuite.FrameLoad). A budget may be tightened from evidence and never loosened.
    private static readonly TickBudget GameFrameBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    private IdleGameFrameLoad? _frame;

    private BenchmarkScenario GameFrameScenario() =>
        new(GameFrameName, IdleGameFrameLoad.Warmup, IdleGameFrameLoad.Measured, GameFrameBudget,
            time =>
            {
                ReleaseTheLatestDrawnPass();
                var frame = new IdleGameFrameLoad();
                _frame = frame;
                return frame.Start(time);
            })
        {
            // The packs the game was opened from, the crowd standing in its yard, the screen as a widget
            // tree, and the slowest completed frame as it was submitted (.claude/rules/visibility.md).
            LastTickJson = () => _frame!.Report(),
            Faults = () => _frame!.Faults(),

            // The backend, the frame's size and the queue depth are the shape its baseline is stored under:
            // none of them is in the name, and each of them changes what a frame costs (progress.md, T8).
            MeasuredUnder = () => _frame!.MeasuredUnder(),

            // A frame of a game allocates nothing in steady state, on the thread that draws or on the thread
            // that rasterizes its glyphs: the atlas is whole before the first measured frame, so the glyph
            // thread has nothing left to do while they run (.claude/rules/performance.md).
            AllocatedOnOtherThreads = () => _frame?.BytesTheGlyphThreadAllocated ?? 0,
        };
}
