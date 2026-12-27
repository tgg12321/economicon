// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>
/// Every speed scene <c>econ scenes</c> measures, grouped into the passes it measures them in: the developer
/// tools over the drawn table, the inspector and the profiler view, mod development mode reloading under a
/// running screen, the control screen's tree read every frame, the replay scrubber's jump, the idle game's
/// frame on every screen with its autosave and its catch-up, and the report flow from the press to the
/// bundle. These are the scenes the seven measuring tasks of the merged goals ask for
/// (work/tool-speed-scenes/goal.md, <c>Why</c>); <c>benchmarks/speed-scenes.md</c> says which scene answers
/// which of them.
/// </summary>
/// <remarks>
/// The drawn scenes of the presentation epic are not here: one command already measures those, and it
/// measures them over a window and beside a load of its own
/// (<see cref="PresentationAcceptance"/>).
/// </remarks>
internal static class SpeedScenes
{
    /// <summary>
    /// The passes, in the order one command runs them. The hidden presentation scenes first, because they
    /// are the longest and need nothing of the screen; then the report flow, which takes a window of the
    /// owner's own; then the game's.
    /// </summary>
    public static ImmutableArray<SpeedScenePass> Passes { get; } =
    [
        new(
            PresentationSuite.Name,
            [
                PresentationSuite.TreeReadName,
                PresentationSuite.DevToolsConsoleClosedName,
                PresentationSuite.DevToolsConsoleName,
                PresentationSuite.DevToolsInspectorName,
                PresentationSuite.ModDevModeOffName,
                PresentationSuite.ModDevModeName,
                PresentationSuite.ReplayScrubName,
            ]),

        // The report flow alone, with the visible window its own acceptance asks for: the window is a word of
        // the whole pass, and a scene measured in one is measured under another shape than the same scene
        // hidden, which is what its baseline is stored under (work/report-hotkey/plan.json, T10;
        // MomentReportLoad.MeasuredUnder).
        new(PresentationSuite.Name, [PresentationSuite.MomentReportName])
        {
            AlsoAsks = ["--visible-window"],
        },

        // The game's screens read from the game's own suite, so a screen its pack gains is measured here
        // without this list being touched (IdleGameSuite.Screens).
        new(
            IdleGameSuite.Name,
            [
                .. IdleGameSuite.Screens.Select(IdleGameSuite.FrameRowOf),
                IdleGameSuite.SavingName,
                IdleGameSuite.CatchUpFramesName,
            ]),
    ];
}
