// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.DevTools;

/// <summary>
/// What the tools' profiler shows and what a click on one of its buttons asks the run for. The tools share
/// one view model, because a screen is written against one (<c>docs/design</c>, section 9), so the profiler's
/// own values and commands are declared here and the work behind them is <see cref="ProfilerPanel"/>'s.
/// </summary>
internal sealed partial class ToolsView
{
    private readonly ProfilerPanel _profiler;

    /// <summary>Which tick boundary the systems on show came from, and over how many ticks they were timed.</summary>
    [Bound("profiler-state")]
    public partial string ProfilerState { get; set; }

    /// <summary>Which part of the systems listing is on show, or why the last asking was refused.</summary>
    [Bound("profiler-page")]
    public partial string ProfilerPage { get; set; }

    /// <summary>The world's systems under the module that brought each, with what their ticks cost.</summary>
    [Bound("profiler-systems")]
    public partial string ProfilerSystems { get; set; }

    /// <summary>How many frames went over the hitch budget and how many of them were kept in full.</summary>
    [Bound("profiler-hitch-state")]
    public partial string ProfilerHitchState { get; set; }

    /// <summary>The frames that went over the budget, each with the zones that frame was in under it.</summary>
    [Bound("profiler-hitches")]
    public partial string ProfilerHitches { get; set; }

    /// <summary>
    /// The passes of the frame last submitted, each with what recording it cost, as characters: what the
    /// profiler's own widget is told to say every frame, as the console's transcript is.
    /// </summary>
    internal ReadOnlySpan<char> FramePasses => _profiler.FramePasses;

    /// <summary>Asks the run which systems it runs and what their ticks cost.</summary>
    [Bound("profile")]
    public void Profile() => _profiler.Ask();

    /// <summary>Asks for the page of systems after the one on show.</summary>
    [Bound("profile-forward")]
    public void ProfileForward() => _profiler.PageForward();

    /// <summary>Asks for the page of systems before the one on show.</summary>
    [Bound("profile-back")]
    public void ProfileBack() => _profiler.PageBack();

    /// <summary>
    /// Writes the passes of the frame the host last submitted into the profiler's own buffer, which the
    /// tools' frame then tells the widget. Allocates nothing.
    /// </summary>
    internal void ReadTheFramesPasses() => _profiler.ReadTheFramesPasses();

    /// <summary>
    /// Takes whatever frames of the run went over the hitch budget since the last frame. A frame where
    /// none did compares two counts and allocates nothing.
    /// </summary>
    internal void ReadWhatWentOverTheBudget() => _profiler.ReadWhatWentOverTheBudget();

    // What the profiler's widgets say before the run has been asked anything, so a pack's layout shows why
    // each of them is empty rather than standing blank.
    private void ShowTheProfilerBeforeAnythingIsAsked()
    {
        ProfilerState = _profiler.Showing;
        ProfilerPage = _profiler.Page;
        ProfilerSystems = _profiler.Systems;
        ProfilerHitchState = _profiler.HitchState;
        ProfilerHitches = _profiler.Hitches;
    }

    // Writes whatever the profiler shows that has moved into its own values. One string per answer, which is
    // as often as a developer clicks.
    private void ShowWhatTheProfilerMoved()
    {
        if (!_profiler.Moved)
        {
            return;
        }

        _profiler.TakeWhatMoved();
        ProfilerState = _profiler.Showing;
        ProfilerPage = _profiler.Page;
        ProfilerSystems = _profiler.Systems;
        ProfilerHitchState = _profiler.HitchState;
        ProfilerHitches = _profiler.Hitches;
    }
}
