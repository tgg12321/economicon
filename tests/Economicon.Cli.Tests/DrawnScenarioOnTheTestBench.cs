// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli.Tests;

/// <summary>
/// A drawn scenario on the test rig, whose every frame takes the same spans however often it is run: the
/// clock moves on by the whole CPU frame while the frame draws, the evidence says how much of that the GPU
/// and the display made it wait, and the GPU finishes each frame while the next one draws. The two timing
/// policies that judge the engine's own frame rather than the intervals between completions - the nightly
/// run and a scene that declares it for itself - are both measured against this one scenario, so the numbers
/// they are read on are the same on every machine.
/// </summary>
internal static class DrawnScenarioOnTheTestBench
{
    /// <summary>The whole CPU frame of every frame it draws, in microseconds.</summary>
    internal const long CpuFrameMicroseconds = 500;

    /// <summary>How much of that frame the GPU made it wait, in microseconds.</summary>
    internal const long WaitedForTheGpuMicroseconds = 300;

    /// <summary>The interval between one frame's completion and the next's, in microseconds.</summary>
    internal const long GpuIntervalMicroseconds = 9_000;

    /// <summary>The name every scenario here is declared under.</summary>
    internal const string TheScenario = "test:frames";

    /// <summary>What the scenario says it drew under, which its baseline is stored under beside the clock.</summary>
    internal const string TheShape = "test backend, 8x8, 2 frames in flight";

    /// <summary>
    /// The scenario, drawn through a <see cref="FramePass"/> on <paramref name="clock"/>.
    /// </summary>
    /// <param name="clock">The clock the pass and the frames both read.</param>
    /// <param name="allocatingFrames">Whether every frame allocates, for the zero-byte rule.</param>
    /// <param name="shape">What it says it was measured under, or none at all.</param>
    /// <param name="waitedForTheWindow">
    /// How much of each CPU frame the display made it wait, in microseconds: none unless a test about a scene
    /// drawing into a visible window says so.
    /// </param>
    /// <param name="waitedForTheGpu">
    /// How much of each CPU frame the GPU made it wait, in microseconds, which a test that needs the engine's
    /// own frame over the budget lowers.
    /// </param>
    /// <param name="itsOwnClock">
    /// Whether the scenario declares that its frames are judged on the engine's own CPU frame
    /// (<see cref="BenchmarkScenario.TimedOnTheCpuFrameLessItsWaits"/>).
    /// </param>
    internal static BenchmarkScenario Of(
        FakeClock clock, bool allocatingFrames = false, string? shape = TheShape,
        long waitedForTheWindow = 0, long waitedForTheGpu = WaitedForTheGpuMicroseconds,
        bool itsOwnClock = false) =>
        new(
            TheScenario,
            TestBench.WarmUpTicks,
            TestBench.MeasuredTicks,
            TestBench.Budget,
            _ =>
            {
                long submitted = 0;
                long completed = 0;
                var frames = new FramePass(
                    () =>
                    {
                        // Three microseconds less: the pass reads the clock before the frame and after it,
                        // and the frame zone it opens around the draw reads it twice more. Each reading moves
                        // this clock on by one (FakeClock).
                        clock.Advance(CpuFrameMicroseconds - 3);
                        submitted++;
                        completed = submitted - 1;
                        if (allocatingFrames)
                        {
                            GC.KeepAlive(new object());
                        }
                    },
                    () => new FrameEvidence(submitted, submitted * 2, default, default, 3, 7, 11)
                    {
                        WaitedForAFrameInFlight = TimeSpan.FromMicroseconds(waitedForTheGpu),
                        WaitedForTheWindowsNextImage = TimeSpan.FromMicroseconds(waitedForTheWindow),
                    },
                    () => completed,
                    _ => TimeSpan.FromMicroseconds(GpuIntervalMicroseconds),
                    () => completed = submitted,
                    clock);
                return frames.Tick;
            })
        {
            MeasuredUnder = shape is null ? null : () => shape,
            TickThreadMustAllocateNothing = true,
            TimedOnTheCpuFrameLessItsWaits = itsOwnClock,
        };
}
