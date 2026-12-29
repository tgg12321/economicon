// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>The lit planet scene's name under this suite.</summary>
    internal const string PlanetLoadName = $"{Name}:planet-load";

    private PlanetLoad? _planetLoad;

    // The goal's own frame for this scene: a median of 3 ms, the 6.9 ms a game at 144 fps has at the 99th
    // percentile and no frame over twice it, over at least a thousand measured frames (goal.md, *Performance*).
    private BenchmarkScenario PlanetLoadScenario() =>
        new(PlanetLoadName, 60, 1_001,
            new TickBudget(
                TimeSpan.FromMilliseconds(3), TimeSpan.FromMilliseconds(6.9), TimeSpan.FromMilliseconds(13.9)),
            StartPlanetLoad)
        {
            Produced = () => _planetLoad?.Produced ?? "no pass",
            MeasuredUnder = () => _planetLoad!.MeasuredUnder(),
            LastTickJson = () => _planetLoad?.LastFrameJson ?? "null",
            AllocatedOnOtherThreads = () => _planetLoad?.BytesAllocatedOffTheFrame ?? 0,
            SavePicture = path =>
                (_planetLoad ?? throw new InvalidOperationException("No planet frame.")).SavePicture(path),
        };

    private Action<long> StartPlanetLoad(TimeProvider time)
    {
        ReleaseTheLatestPass();
        _planetLoad = new PlanetLoad();
        return _planetLoad.FrameTick(time);
    }
}
