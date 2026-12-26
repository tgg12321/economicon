// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.DevTools;

/// <summary>
/// What the scrubber panel's own widgets read and what their two buttons give: the recording named is opened
/// and the tick typed is jumped to through the calls a game's program handed in, and where the playback
/// stands is read once a frame (work/m5-replay-scrubber/plan.json, T4).
/// </summary>
internal sealed partial class ToolsView
{
    private readonly ReplayScrubber _scrubber;

    // What is standing in the scrubber's two fields, read off them before a command is given: a command takes
    // no argument, so what was typed reaches this view that way, as the console's line does.
    private readonly char[] _recordingNamed = new char[ToolsScreen.MostCharactersALineHolds];
    private readonly char[] _tickAsked = new char[ToolsScreen.MostCharactersALineHolds];

    private int _recordingNamedLength;
    private int _tickAskedLength;

    /// <summary>
    /// What the last opening of a recording or jump was answered with, which is the reason a refused one was
    /// refused for.
    /// </summary>
    [Bound("scrub-answer")]
    public partial string ScrubAnswer { get; set; }

    /// <summary>
    /// Why the playback stopped short of the tick it was asked for, with the tick it stopped at. Nothing at
    /// all while nothing stopped it, which is what opening another recording or asking for another jump
    /// leaves it saying.
    /// </summary>
    [Bound("scrub-stop")]
    public partial string ScrubStop { get; set; }

    /// <summary>
    /// What the playback's own thread failed the last jump with, and nothing at all while nothing failed it:
    /// a jump fails where it plays and not where the panel asked for it (.claude/rules/visibility.md).
    /// </summary>
    [Bound("scrub-failure")]
    public partial string ScrubFailure { get; set; }

    /// <summary>
    /// Where the playback stands, as characters: what the scrubber's own widget is told to say every frame,
    /// because the tick moves on every frame of a jump and a frame allocates nothing.
    /// </summary>
    internal ReadOnlySpan<char> ScrubState => _scrubber.State;

    /// <summary>Opens the recording standing in the scrubber's own field.</summary>
    [Bound("open-recording")]
    public void OpenTheRecording()
    {
        _scrubber.Open(_recordingNamed.AsSpan(0, _recordingNamedLength));
        ShowWhatTheScrubberMoved();
    }

    /// <summary>Moves the playback to the tick standing in the scrubber's own field.</summary>
    [Bound("jump-to-tick")]
    public void JumpToTheTick()
    {
        _scrubber.JumpTo(_tickAsked.AsSpan(0, _tickAskedLength));
        ShowWhatTheScrubberMoved();
    }

    /// <summary>Whether the scrubber opened the name that was standing in the panel's own field.</summary>
    internal bool ScrubberTookTheName => _scrubber.TookTheName;

    /// <summary>Whether the scrubber asked for the tick that was standing in the panel's own field.</summary>
    internal bool ScrubberTookTheTick => _scrubber.TookTheTick;

    /// <summary>Takes what the scrubber used, once the tools have emptied those fields.</summary>
    internal void ForgetWhatTheScrubberTook() => _scrubber.TakeWhatItUsed();

    /// <summary>What is standing in the field a recording is named in.</summary>
    internal void TypedAsTheRecording(ReadOnlySpan<char> named) =>
        _recordingNamedLength = Copied(named, _recordingNamed);

    /// <summary>What is standing in the field a tick is typed into.</summary>
    internal void TypedAsTheTick(ReadOnlySpan<char> tick) => _tickAskedLength = Copied(tick, _tickAsked);

    /// <summary>
    /// Reads where the playback stands into the panel's own line and shows a stop it has not shown yet. A
    /// frame on which nothing of it moved builds no string and allocates nothing.
    /// </summary>
    internal void ReadWhereTheScrubStands()
    {
        _scrubber.ReadWhereItStands();
        ShowWhatTheScrubberMoved();
        if (!_scrubber.ThePlaybackMoved)
        {
            return;
        }

        _scrubber.TakeThatItMoved();
        FollowTheWorldThePlaybackNowHolds();
    }

    // The other three tools over a world the playback has replayed to another tick: each drops what it is
    // showing of the world before the jump and asks the run for that page again, because a page, a history
    // and a systems listing are each of one tick boundary of one world and the playback has left it
    // (work/m5-replay-scrubber/plan.json, T5). The one state channel carries them in the turns it always
    // does, so nothing here waits for the simulation and a tool nobody has asked anything of asks nothing.
    private void FollowTheWorldThePlaybackNowHolds()
    {
        _inspector.AskTheWorldItNowHoldsAgain();
        _plots.DrawTheHistoriesAgain();
        _profiler.AskTheWorldItNowHoldsAgain();
        ShowWhatTheInspectorMoved();
        ShowWhatTheProfilerMoved();
    }

    // What the panel's three values say before a recording has been opened, so a pack's layout shows why
    // each of them is empty rather than standing blank.
    private void ShowTheScrubberBeforeARecordingIsOpened()
    {
        ScrubAnswer = _scrubber.Answer;
        ScrubStop = _scrubber.Stopped;
        ScrubFailure = _scrubber.Failed;
        _scrubber.TakeWhatMoved();
    }

    // Writes what the panel's three values say into them, where any of them moved.
    private void ShowWhatTheScrubberMoved()
    {
        if (!_scrubber.Moved)
        {
            return;
        }

        _scrubber.TakeWhatMoved();
        ScrubAnswer = _scrubber.Answer;
        ScrubStop = _scrubber.Stopped;
        ScrubFailure = _scrubber.Failed;
    }
}
