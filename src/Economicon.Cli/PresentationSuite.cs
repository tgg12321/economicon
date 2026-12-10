// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The benchmark scenarios of the engine's presentation: the suite <c>presentation</c>, which measures a
/// frame rather than a tick - the event pump, the input state and, as later goals land, what is drawn. It is
/// a suite of its own because its scenarios open a window and start SDL, and <c>econ bench engine</c> must
/// stay free of both: <c>econ bench</c> makes a suite only once the command line has named it
/// (<see cref="BenchCommand"/>). The suite keeps what the latest pass of a scenario made, as the engine's own
/// suite does, so what really ran can be read after the pass. Public so the tests can run it.
/// </summary>
public sealed class PresentationSuite : IDisposable
{
    /// <summary>The suite's name: the pack part of every scenario name below.</summary>
    public const string Name = "presentation";

    // Frames enough that a stray allocation of a few bytes a frame cannot hide in the count and the median
    // sits on a frame of its own, and few enough that a pass is milliseconds: a frame was measured at
    // 0.0013 ms (work/m4-platform-input/progress.md, T1). The counts the allocation test runs with
    // (EventPumpAllocationTests), so the pass and the test measure the same frames.
    private const int InputFrameWarmUpFrames = 64;
    private const int InputFrameMeasuredFrames = 1_024;

    // The epic's budget for a frame of input: a median of a tenth of a millisecond, which is a seventieth of
    // the 6.9 ms frame a game at 144 fps has (goal.md, *Performance*; design section 9). The 99th percentile
    // and the maximum are this task's, measured on the owner's PC (progress.md, T6): a frame of input is
    // microseconds, so both are far under a frame, and the maximum leaves room for the scheduler to take the
    // thread away once in a pass on a machine the owner is playing on. A provisional budget may be tightened
    // from a measurement and never loosened.
    private static readonly TickBudget InputFrameBudget = new(
        Median: TimeSpan.FromMilliseconds(0.1),
        Percentile99: TimeSpan.FromMilliseconds(0.2),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    private InputFrameLoad? _inputFrame;

    /// <summary>
    /// The events the frame scenario injects before every frame, for a test and a report to read the number
    /// off the load itself.
    /// </summary>
    public static int InputFrameEventsPerFrame => InputFrameLoad.EventsPerFrame;

    /// <summary>The name of the gamepad the frame scenario plugs in, which its frame's state reads back.</summary>
    public static string InputFramePadName => InputFrameLoad.PadName;

    /// <summary>The frames one pass of the frame scenario pumps, warm-up and measured together.</summary>
    public static int InputFrameFrames => InputFrameWarmUpFrames + InputFrameMeasuredFrames;

    /// <summary>The suite's scenarios, in the order a pass runs them. Nothing of them runs until one starts.</summary>
    public BenchmarkScenario[] Scenarios() => [InputFrameScenario()];

    /// <summary>Closes the window of the latest pass and shuts SDL down.</summary>
    public void Dispose()
    {
        _inputFrame?.Dispose();
        _inputFrame = null;
    }

    private BenchmarkScenario InputFrameScenario() =>
        new(
            $"{Name}:input-frame", InputFrameWarmUpFrames, InputFrameMeasuredFrames, InputFrameBudget,
            StartInputFrame)
        {
            // The burst is injected between frames, where it is not timed: what the budget is a promise about
            // is the pump and the input state, from the start of the frame to the state being complete
            // (goal.md, *Performance*).
            BeforeEachTick = frame => _inputFrame?.InjectAFrameOfPlay(frame),

            // The frames the pass pumped and the last one's input state, which says the frames really ran and
            // what the burst came to: a pass that skipped a frame would reach another count, and a burst that
            // stopped arriving another state (goal.md, *Visibility*).
            Produced = () => _inputFrame is { } load
                ? $"{load.Frames} frames, {load.LastFrameJson()}"
                : "no pass",
        };

    // A load of its own for every start, as the engine suite's scenarios have: SDL, the window, the pump and
    // the pad are made here, so a measured frame only pumps. The pass before it is shut down first, because
    // one App owns SDL's process-wide state and only one may exist at a time; the last pass goes on dispose.
    private Action<long> StartInputFrame(TimeProvider time)
    {
        _inputFrame?.Dispose();
        _inputFrame = null;

        var load = new InputFrameLoad();
        _inputFrame = load;

        return _ => load.RunFrame();
    }
}
