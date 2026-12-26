// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;

namespace Economicon.Cli;

public sealed partial class PresentationSuite
{
    // One frame in flight is a drained queue by definition: the renderer waits for the previous frame to
    // complete before recording the next, which is not what a game does and costs Direct3D 12 milliseconds of
    // CPU in the first draw of every command buffer. The rows measure the depth games run at.
    /// <summary>The frames the host rows keep in flight unless the command line asks for another depth.</summary>
    public const int HostFramesInFlight = RendererSettings.DefaultFramesInFlight;

    private HostLoad? _hostLoad;

    /// <summary>How many frames the host rows keep in flight, unless <c>--frames-in-flight</c> says another depth.</summary>
    public int FramesInFlight { get; init; } = HostFramesInFlight;

    /// <summary>Report where each host frame's time went beside the row (<c>--trace-fences</c>).</summary>
    public bool TraceFences { get; init; }

    private BenchmarkScenario HostScenario(int rate) =>
        new(rate == 0 ? "presentation:host-paused" : FormattableString.Invariant($"presentation:host-{rate}"),
            HostLoad.Warmup, HostLoad.Measured, new TickBudget(TimeSpan.FromMilliseconds(2),
                TimeSpan.FromMilliseconds(6.9), TimeSpan.FromMilliseconds(13.9)), time =>
            {
                ReleaseTheLatestPass();
                _hostLoad = new HostLoad(rate, FramesInFlight, TraceFences);
                return _hostLoad.Start(time);
            })
        {
            LastTickJson = () => _hostLoad!.Report(),
            Faults = () => _hostLoad!.Faults(),
        };
}
