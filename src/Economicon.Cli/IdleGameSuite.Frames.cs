// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;
using IdleGame.Presentation;

namespace Economicon.Cli;

/// <content>
/// The game's drawn rows: the frame on every screen its pack declares, the frame while the game saves itself,
/// and the catch-up of a game put down for eight hours (work/m7-idle-game/plan.json, T10). They sit in the
/// game's own suite beside its tick, because whoever times the game asks for the game.
/// </content>
public sealed partial class IdleGameSuite
{
    /// <summary>The row that plays the game while its own timer writes a save.</summary>
    public const string SavingName = $"{Name}:frame-saving";

    /// <summary>
    /// The row that carries a game put down for eight hours on, a frame at a time. <see cref="CatchUpName"/>
    /// measures the same absence by the slice the simulation runs, and is the one a budget judges.
    /// </summary>
    public const string CatchUpFramesName = $"{Name}:frame-catch-up";

    /// <summary>
    /// How long the catch-up row's game was put down for: eight hours, a night away, which the measurement
    /// names (work/m7-idle-game/plan.json, T10).
    /// </summary>
    public static TimeSpan TheAbsenceCarriedOn => TimeSpan.FromHours(8);

    // The run length of the drawn rows, which is the engine's for its own interface scenes: an odd count of
    // at least a thousand frames, after sixty that let the GPU's clocks climb (PresentationSuite.TextLoad).
    private const int FrameWarmUpFrames = 60;
    private const int FrameMeasuredFrames = 1_001;

    // The frames the saving row may go on for past its count while a save of the game's own timer is still to
    // be written. The timer fires after a second of wall clock, and a frame of this game on a PC with a GPU
    // costs well under a millisecond, so a second can take tens of thousands of frames; this is several
    // times that. The window closes as soon as a save has been written, so the bound is only ever reached by
    // a save that never comes, and the row's own fault is what fails it then.
    private const int SavingMostExtraFrames = 500_000;

    // The frames the catch-up row may go on for past its count while a tick the game missed is still to run.
    // Eight hours at the game's own rate is 576,000 ticks and a frame asks for a slice of 200 of them
    // (CatchingUp.TicksPerSlice), so the absence needs about 2,880 frames of its own; this is twenty times
    // what it has needed, and is reached only by a catch-up that stalls, which the row then faults on.
    private const int CatchUpMostExtraFrames = 60_000;

    // The budget the goal states for a frame of this game: no frame over 13.9 ms and a 99th percentile at or
    // under the 6.9 ms frame a game at 144 fps has (work/m7-idle-game/plan.json, T10; design section 9). The
    // goal names no median, and a median above the 99th percentile is impossible, so the median is held to
    // the same 6.9 ms: it never binds where the 99th percentile already does, and nothing here is looser than
    // the goal's own numbers. A budget may be tightened from evidence and never loosened.
    private static readonly TickBudget FrameBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    // The catch-up has no limit to hold: the measurement asks what carrying a night's absence on takes and
    // what it ran, for the epic to set a budget from (work/m7-idle-game/plan.json, T10). TimeSpan.MaxValue is
    // how a scenario says nothing judges its tick (PassTimeLimit).
    private static readonly TickBudget NothingJudgesTheCatchUp = new(
        Median: TimeSpan.MaxValue,
        Percentile99: TimeSpan.MaxValue,
        Maximum: TimeSpan.MaxValue);

    // The screens the game's pack declares, in the order its layout file names them, each the whole of one
    // row: the pack is the game's own and travels beside econ, and a test holds this list to every screen it
    // declares (IdleFrameRowTests).
    private static readonly ImmutableArray<string> TheScreens =
    [
        GameScreens.Workshops.ToString(),
        GameScreens.Market.ToString(),
        GameScreens.Upgrades.ToString(),
        GameScreens.Settings.ToString(),
    ];

    // Whichever drawn row ran last: each owns SDL's process-wide state for the life of its pass and only one
    // App may exist at a time, so a start releases the pass before it (PresentationSuite.ReleaseTheLatestPass).
    private IdleFrameLoad? _drawn;

    /// <summary>The screens of the game, one row each, as the rows name them.</summary>
    public static ImmutableArray<string> Screens => TheScreens;

    /// <summary>The row a screen is measured under.</summary>
    public static string FrameRowOf(string screen) =>
        $"{Name}:frame-{IdleFrameLoad.NameOf(screen)}";

    private IEnumerable<BenchmarkScenario> DrawnScenarios()
    {
        foreach (var screen in TheScreens)
        {
            yield return FrameScenario(screen);
        }

        yield return SavingScenario();
        yield return CatchUpFramesScenario();
    }

    private BenchmarkScenario FrameScenario(string screen) =>
        DrawnScenario(
            FrameRowOf(screen),
            FrameMeasuredFrames,
            FrameBudget,
            FrameMeasuredFrames,
            () => IdleFrameLoad.Showing(screen));

    private BenchmarkScenario SavingScenario() =>
        DrawnScenario(
            SavingName,
            FrameMeasuredFrames,
            FrameBudget,
            FrameMeasuredFrames + SavingMostExtraFrames,
            IdleFrameLoad.SavingItself);

    private BenchmarkScenario CatchUpFramesScenario() =>
        DrawnScenario(
            CatchUpFramesName,
            FrameMeasuredFrames,
            NothingJudgesTheCatchUp,
            FrameMeasuredFrames + CatchUpMostExtraFrames,
            () => IdleFrameLoad.CatchingUpOn(TheAbsenceCarriedOn));

    // The rows of this file and the frame of a normal game (GameFrameScenario) both open SDL, so whichever ran
    // last is closed before the next one starts, when a run measures the whole suite in one process.
    private void ReleaseTheLatestDrawnPass()
    {
        _drawn?.Dispose();
        _drawn = null;
        _frame?.Dispose();
        _frame = null;
    }

    /// <summary>
    /// One drawn row over a scene of the caller's, which is how a test runs the rows' wiring over a short
    /// pass.
    /// </summary>
    internal BenchmarkScenario DrawnScenario(
        string name, int measuredFrames, TickBudget budget, int mostMeasuredFrames, Func<IdleFrameLoad> scene)
    {
        IdleFrameLoad? drawn = null;
        return new(
            name,
            FrameWarmUpFrames,
            measuredFrames,
            budget,
            time =>
            {
                ReleaseTheLatestDrawnPass();
                drawn = scene();
                _drawn = drawn;
                return drawn.FrameTick(time);
            })
        {
            // The frames the warm-up drew are the scene's own; what the row reports it counts from here
            // (IdleFrameLoad.TheRowBegins). The bench runs this before each tick, warm-up and measured alike,
            // and the last call before the measured window is the one that matters.
            BeforeEachTick = tick => { if (tick == FrameWarmUpFrames) { drawn!.TheRowBegins(); } },
            MoreMeasuredTicksNeeded = () => drawn!.SomethingIsStillToCome,
            MostMeasuredTicks = mostMeasuredFrames,
            Produced = () => drawn?.Produced ?? "no pass",
            Counts = () => drawn!.Counts(),
            LastTickJson = () => drawn?.LastFrameJson ?? "null",
            MeasuredUnder = () => drawn!.MeasuredUnder,
            Faults = () => drawn!.Faults(),
            AllocatedOnOtherThreads = () => drawn?.BytesTheOtherThreadsAllocated ?? 0,
        };
    }
}
