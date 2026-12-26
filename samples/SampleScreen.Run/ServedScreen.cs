// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.UI;
using SampleScreen.Presentation;

namespace SampleScreen.Run;

/// <summary>
/// The sample's screen as an agent reaches it: the point of each frame where the screen stands still, so a
/// client can read the tree or drive one input there (<see cref="ScreenReads"/>), and the clock a hover and
/// a press are timed by. The screen is laid out by the frame itself (<see cref="DrawnScreen"/>) and served
/// straight after, which is why this lays nothing out: an input applied here reaches the screen the frame
/// just drew, and shows in the first frame begun after it.
/// </summary>
/// <param name="view">The screen each frame lays out, whose tree is read and driven.</param>
internal sealed class ServedScreen(ScreenView view) : IDisposable
{
    private readonly ScreenReads _reads = new();

    // What a frame of this screen is timed by. A hover rests and a press lands against the frames reported to
    // the screen and against no other clock, so an injected input carries the time of the frame serving it.
    private readonly Stopwatch _since = Stopwatch.StartNew();

    /// <summary>What a client reads the screen through and drives it by.</summary>
    public ScreenReads Reads => _reads;

    /// <summary>When the frame being served is, on the clock the screen's frames are timed by.</summary>
    public long AtMilliseconds => (long)_since.Elapsed.TotalMilliseconds;

    /// <summary>
    /// Serves whatever a client asked of the screen at <paramref name="frame"/>, which the frame that drew it
    /// numbers. Called by the thread that draws, once a frame, after that frame laid the screen out.
    /// </summary>
    public void Serve(long frame) => _reads.ServeTheFrame(view.Tree, frame);

    /// <summary>
    /// Clicks <paramref name="id"/> and gives whatever command the widget the click landed on was bound to,
    /// which is the step a game's own frame takes once the pointer has been reported.
    /// </summary>
    /// <remarks>
    /// The frame's own screen is not handed in, as it is to the engine's <see cref="DrivenInput"/>: the click
    /// goes through the view, so the bindings it was opened with are what turn the click into a command, and
    /// the tree it clicks is the one that frame laid out either way.
    /// </remarks>
    /// <param name="id">The widget to click, as the tree writes its ID.</param>
    /// <param name="atMilliseconds">When the frame applying it is, on the screen's own clock.</param>
    public InputRefusal ClickAndGiveWhatIsBound(string id, long atMilliseconds) =>
        view.Click(id, atMilliseconds);

    /// <summary>Gives up the writer every answer of this screen was written with.</summary>
    public void Dispose() => _reads.Dispose();
}
