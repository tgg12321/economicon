// SPDX-License-Identifier: AGPL-3.0-only

#if ECONOMICON_ZONES && ECONOMICON_DEVELOPMENT_TOOLS
using Economicon.Core;
#endif
using Economicon.Host;

namespace SampleScene.Run;

/// <summary>
/// A development build of the sample watches its own frames: one over the budget keeps the zones it was in,
/// the tools' profiler panel lists it, and a client reads it off <c>host:frame</c>, with no switch for the
/// developer to find and whether or not the run is in mod-development mode. Compiled out of a shipped build
/// with the zones themselves (quality/Economicon.props, design section 9).
/// </summary>
internal static class WatchedFrames
{
#if ECONOMICON_ZONES && ECONOMICON_DEVELOPMENT_TOOLS
    /// <summary>
    /// What a frame of this run has to pass to be a hitch: twice the 6.9 ms a frame has at 144 fps, which is
    /// the "no frame over" half of the goal's own budget (work/m5-inspector-profiler/goal.md,
    /// <i>Performance</i>).
    /// </summary>
    private const double TheHitchBudgetMilliseconds = 13.9;
#endif

    /// <summary>
    /// Watches the frames of <paramref name="host"/> and hands it back. A run that only takes a picture is
    /// left alone: a slow frame is a line in the profiler panel, so how busy the PC was would be drawn into
    /// the picture and counted among the bytes of its steady frames.
    /// </summary>
    internal static GameHost Of(GameHost host, bool onlyTakesAPicture)
    {
#if ECONOMICON_ZONES && ECONOMICON_DEVELOPMENT_TOOLS
        if (!onlyTakesAPicture)
        {
            host.Profiler = new Profiler(TimeProvider.System, CapturedHitches.ZonesAHitch);
            host.CaptureHitchesOver(TimeSpan.FromMilliseconds(TheHitchBudgetMilliseconds));
        }
#endif

        return host;
    }
}
