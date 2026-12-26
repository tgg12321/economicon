// SPDX-License-Identifier: AGPL-3.0-only

#if ECONOMICON_ZONES && ECONOMICON_DEVELOPMENT_TOOLS
using Economicon.Core;
#endif
using Economicon.Host;

namespace SampleScene.Run;

/// <summary>
/// The sample watches its own frames: every run counts the frames that come in late under the cause each
/// frame's own numbers put it down to, and a development build also keeps the zones a frame over the budget
/// was in, which the tools' profiler panel lists. A client reads both off <c>host:frame</c>, with no switch
/// for the developer to find and whether or not the run is in mod-development mode. The zones, and the
/// capture that keeps them, are compiled out of a shipped build (quality/Economicon.props, design section 9);
/// the counting is not, because it keeps nothing and costs a frame one judgement.
/// </summary>
internal static class WatchedFrames
{
    /// <summary>
    /// What a frame of this run has to stay inside not to be late. Judged on the whole frame, waiting for
    /// the window's next image and all, so it allows for the 13.89 ms one skipped refresh of a 144 Hz screen
    /// reads as and the ordinary jitter on top of it: a frame over this is one a player could see
    /// (work/even-frames/goal.md, <i>Done when</i>).
    /// </summary>
    private const double TheLateFrameBudgetMilliseconds = 14.5;

#if ECONOMICON_ZONES && ECONOMICON_DEVELOPMENT_TOOLS
    /// <summary>
    /// What a frame of this run has to pass to be a hitch: twice the 6.9 ms a frame has at 144 fps, which is
    /// the "no frame over" half of the goal's own budget (work/m5-inspector-profiler/goal.md,
    /// <i>Performance</i>). Lower than the budget above because a hitch is judged on the frame's own work
    /// with the waits taken out, and a late frame on the wall clock a player sees.
    /// </summary>
    private const double TheHitchBudgetMilliseconds = 13.9;
#endif

    /// <summary>
    /// Watches the frames of <paramref name="host"/> and hands it back. A run that only takes a picture
    /// keeps no zones: a slow frame is a line in the profiler panel, so how busy the PC was would be drawn
    /// into the picture and counted among the bytes of its steady frames. It is still counted, because
    /// counting draws nothing and allocates nothing.
    /// </summary>
    internal static GameHost Of(GameHost host, bool onlyTakesAPicture)
    {
        host.CountLateFramesOver(TimeSpan.FromMilliseconds(TheLateFrameBudgetMilliseconds));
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
