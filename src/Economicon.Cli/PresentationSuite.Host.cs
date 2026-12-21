// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    private HostLoad? _hostLoad;

    private BenchmarkScenario HostScenario(int rate) =>
        new(rate == 0 ? "presentation:host-paused" : FormattableString.Invariant($"presentation:host-{rate}"),
            HostLoad.Warmup, 1024, new TickBudget(TimeSpan.FromMilliseconds(2),
                TimeSpan.FromMilliseconds(6.9), TimeSpan.FromMilliseconds(13.9)), _ =>
            {
                ReleaseTheLatestPass();
                _hostLoad = new HostLoad(rate);
                return _hostLoad.Start();
            })
        {
            LastTickJson = () => _hostLoad!.Report(),
            Faults = () => _hostLoad!.Faults(),
        };
}
