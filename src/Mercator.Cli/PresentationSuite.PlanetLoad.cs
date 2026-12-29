// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>The lit planet scene's name under this suite, with its records prepared on the frame.</summary>
    internal const string PlanetLoadName = $"{Name}:planet-load";

    /// <summary>
    /// The same planet with the records prepared off the frame, which is the shape a game runs: a scene of
    /// its own beside the one above rather than a change to it, so the numbers of the two are read side by
    /// side and no stored baseline is overwritten (questions.md, A1).
    /// </summary>
    internal const string PlanetLoadOffTheFrameName = $"{Name}:planet-load-off-the-frame";

    private PlanetLoad? _planetLoad;

    // The goal's own frame for this scene: a median of 3 ms, the 6.9 ms a game at 144 fps has at the 99th
    // percentile and no frame over twice it, over at least a thousand measured frames (goal.md, *Performance*).
    // Both shapes are held to it: moving the per-cell work off the frame is what the budget was written for,
    // so the shape that does it may not be measured against an easier one.
    private BenchmarkScenario PlanetLoadScenario(bool offTheFrame) =>
        new(offTheFrame ? PlanetLoadOffTheFrameName : PlanetLoadName, 60, 1_001,
            new TickBudget(
                TimeSpan.FromMilliseconds(3), TimeSpan.FromMilliseconds(6.9), TimeSpan.FromMilliseconds(13.9)),
            time => StartPlanetLoad(time, offTheFrame))
        {
            Produced = () => _planetLoad?.Produced ?? "no pass",
            MeasuredUnder = () => _planetLoad!.MeasuredUnder(),
            LastTickJson = () => _planetLoad?.LastFrameJson ?? "null",
            AllocatedOnOtherThreads = () => _planetLoad?.BytesAllocatedOffTheFrame ?? 0,
            SavePicture = path =>
                (_planetLoad ?? throw new InvalidOperationException("No planet frame.")).SavePicture(path),
        };

    private Action<long> StartPlanetLoad(TimeProvider time, bool offTheFrame)
    {
        ReleaseTheLatestPass();
        _planetLoad = new PlanetLoad(offTheFrame);
        return _planetLoad.FrameTick(time);
    }
}
