// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    /// <summary>The frames the host rows keep in flight unless the command line asks for another depth.</summary>
    public const int HostFramesInFlight = 1;

    private HostLoad? _hostLoad;

    /// <summary>How many frames the host rows keep in flight, one unless <c>--frames-in-flight</c> says more.</summary>
    public int FramesInFlight { get; init; } = HostFramesInFlight;

    /// <summary>Report where each host frame's time went beside the row (<c>--trace-fences</c>).</summary>
    public bool TraceFences { get; init; }

    private BenchmarkScenario HostScenario(int rate) =>
        new(rate == 0 ? "presentation:host-paused" : FormattableString.Invariant($"presentation:host-{rate}"),
            HostLoad.Warmup, HostLoad.Measured, new TickBudget(TimeSpan.FromMilliseconds(2),
                TimeSpan.FromMilliseconds(6.9), TimeSpan.FromMilliseconds(13.9)), _ =>
            {
                ReleaseTheLatestPass();
                _hostLoad = new HostLoad(rate, FramesInFlight, TraceFences);
                return _hostLoad.Start();
            })
        {
            LastTickJson = () => _hostLoad!.Report(),
            Faults = () => _hostLoad!.Faults(),
        };
}
