// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.DevTools;

/// <summary>
/// The tools' scrubber panel: the recording a developer opened, where the playback stands in it, how far a
/// jump has got, and why one stopped. It opens and jumps through the three calls a game's own program handed
/// in (<see cref="ReplayScrubbing"/>) and reads where the playback stands once a frame; nothing here opens a
/// file, plays a tick or waits for one (work/m5-replay-scrubber/plan.json, T4).
/// </summary>
/// <remarks>
/// Where the playback stands is written as characters into a buffer of the panel's own and never as a string:
/// the tick moves on every frame of a jump, and a frame of the tools allocates nothing, which is how the
/// console's transcript and the profiler's frame passes are shown too. What a click is answered with and why
/// the playback stopped move when a developer clicks and when a jump ends, so those are strings the panel's
/// own values hold.
/// </remarks>
internal sealed class ReplayScrubber
{
    /// <summary>What the panel says where the program that composed the tools scrubs no recording at all.</summary>
    internal const string NothingToScrub = "This program is not scrubbing a recording.";

    // How many characters the state line adds around the recording's own name, which is a line long itself:
    // the longest line below is "Recording : jumping to , at tick  of " with four whole numbers in it.
    private const int CharactersTheStateAddsToTheName = 128;

    private const string NoRecordingOpen = "No recording open.";
    private const string NameTheRecording = "Name the recording to open.";
    private const string TypeTheTick = "Type the tick to jump to.";

    private readonly ReplayScrubbing? _scrubbing;

    // Taken once, at setup: the line the panel says, the buffer a game's own call writes its reason into, and
    // the name of the recording that was opened.
    private readonly char[] _state = new char[ToolsScreen.MostCharactersALineHolds + CharactersTheStateAddsToTheName];
    private readonly char[] _answered = new char[ToolsScreen.MostCharactersALineHolds];
    private readonly char[] _recording = new char[ToolsScreen.MostCharactersALineHolds];

    private int _stateLength;
    private int _recordingLength;

    // How many orders the playback had carried when the tools last followed it. It only grows, so a frame
    // that reads a larger number knows the playback has been replayed to another tick since, whoever asked
    // for it: the panel's own buttons, a game's own program, or anything else holding the same playback.
    private long _ordersFollowed;

    // The stop the panel has already shown, by reference: a playback makes another string for each stop, so
    // a reason that is the same object is the same stop and is not shown again. It is taken as shown when a
    // developer opens a recording or asks for a jump, which is what clears the line.
    private string? _stopShown;

    // And the failure it has shown, by reference for the same reason: the playback makes the sentence of a
    // failure once, where it failed (ReplayScrub.WhyItFailed).
    private string? _failureShown;

    /// <summary>The panel over <paramref name="scrubbing"/>, or over nothing where a program handed none.</summary>
    internal ReplayScrubber(ReplayScrubbing? scrubbing)
    {
        _scrubbing = scrubbing;
        if (scrubbing is null)
        {
            // Written once: nothing can move this line, and a program that scrubs nothing must pay nothing
            // for the panel on any frame of its own.
            _stateLength = Copied(NothingToScrub, _state);
            return;
        }

        // Whatever the playback has carried before the tools were open is not a jump they have anything on
        // show from, so the panel starts from it rather than following it.
        _ordersFollowed = scrubbing.WhereItStands().OrdersCarried;
        this.ReadWhereItStands();
    }

    /// <summary>
    /// What the last opening or jump was answered with, which is the reason a refused one was refused for,
    /// and nothing at all while none was refused.
    /// </summary>
    internal string Answer { get; private set; } = string.Empty;

    /// <summary>
    /// Why the playback stopped short of the tick it was asked for, with the tick it stopped at, and nothing
    /// at all while nothing stopped it.
    /// </summary>
    internal string Stopped { get; private set; } = string.Empty;

    /// <summary>
    /// What the playback's own thread failed the last jump with, and nothing at all while nothing failed it.
    /// A jump fails where it plays, so this is the only place a developer reads it without a debugger.
    /// </summary>
    internal string Failed { get; private set; } = string.Empty;

    /// <summary>Whether any of the three lines the panel says moved since the tools last wrote them.</summary>
    internal bool Moved { get; private set; }

    /// <summary>
    /// Whether the playback has been replayed to another tick since the tools last followed it, which is
    /// what has the other tools ask the run again for whatever they show of its world
    /// (<see cref="ToolsView.ReadWhereTheScrubStands"/>). False on every frame of a jump in progress and on
    /// every frame of a program that scrubs nothing.
    /// </summary>
    internal bool ThePlaybackMoved { get; private set; }

    /// <summary>Takes that the playback moved, so the tools follow one jump once.</summary>
    internal void TakeThatItMoved() => this.ThePlaybackMoved = false;

    /// <summary>
    /// Whether the name standing in the panel's field was opened, and the tick standing in its own field was
    /// asked for: the tools empty a field whose text the panel has taken, so the next name or tick typed into
    /// it stands alone (<see cref="ToolsScreen"/>). Nothing is emptied where the panel refused what was typed.
    /// </summary>
    internal bool TookTheName { get; private set; }

    /// <summary>Whether the tick standing in the panel's own field was asked for.</summary>
    internal bool TookTheTick { get; private set; }

    /// <summary>Takes what the panel used, so the fields are emptied once and not on every frame.</summary>
    internal void TakeWhatItUsed()
    {
        this.TookTheName = false;
        this.TookTheTick = false;
    }

    /// <summary>
    /// Where the playback stands, as characters: the recording open, the tick it stands at, the last tick
    /// that recording holds, and the tick a jump in progress is heading for.
    /// </summary>
    internal ReadOnlySpan<char> State => _state.AsSpan(0, _stateLength);

    /// <summary>
    /// Why nothing the tools give would change the world the playback holds, read off the playback at the
    /// moment it is asked, or null where this program scrubs nothing. The tools refuse their own commands
    /// with it (<see cref="ToolsView.Set"/>); a command that was given all the same is refused by the
    /// playback itself, which is where the reason comes from.
    /// </summary>
    internal string? WhyTheWorldTakesNoCommand => _scrubbing?.WhereItStands().TakesNoCommand;

    /// <summary>Takes what moved, so the next frame writes nothing until something moves again.</summary>
    internal void TakeWhatMoved() => this.Moved = false;

    /// <summary>
    /// Opens the recording <paramref name="named"/>, as the panel's own button asks for it. An empty name
    /// opens nothing; a name the game's program cannot find leaves its reason in <see cref="Answer"/> and the
    /// recording that was open still open.
    /// </summary>
    internal void Open(ReadOnlySpan<char> named)
    {
        if (_scrubbing is not { } scrubbing)
        {
            Answered(NothingToScrub);
            return;
        }

        if (named.IsEmpty)
        {
            Answered(NameTheRecording);
            return;
        }

        var standing = scrubbing.WhereItStands().Stopped;
        var refused = Written(scrubbing.Open(named, _answered));
        if (refused > 0)
        {
            // One string per click, which is as often as a developer clicks, as the tunables panel's own
            // answer is.
            Answered(new string(_answered.AsSpan(0, refused)));
            return;
        }

        _recordingLength = Copied(named, _recording);
        this.TookTheName = true;
        Asked(standing);
    }

    /// <summary>
    /// Moves the playback to the tick standing in the panel's own field, which is the scrubber taken to a
    /// tick: a tick that is not a whole number of the recording is refused with the reason, and a jump asked
    /// for while another runs abandons it and goes to the newer tick, which the playback itself does.
    /// </summary>
    internal void JumpTo(ReadOnlySpan<char> tick)
    {
        if (_scrubbing is not { } scrubbing)
        {
            Answered(NothingToScrub);
            return;
        }

        var where = scrubbing.WhereItStands();
        if (where.LastTick == ScrubbedPlayback.BeforeTheFirstTick)
        {
            Answered(NoRecordingOpen);
            return;
        }

        if (tick.IsEmpty)
        {
            Answered(TypeTheTick);
            return;
        }

        if (!long.TryParse(tick, NumberStyles.None, CultureInfo.InvariantCulture, out var asked))
        {
            Answered(string.Create(
                CultureInfo.InvariantCulture, $"'{tick}' is not a tick: type a whole number."));
            return;
        }

        if (asked > where.LastTick)
        {
            Answered(string.Create(
                CultureInfo.InvariantCulture,
                $"This recording holds ticks 0 to {where.LastTick}, so it has no tick {asked}."));
            return;
        }

        scrubbing.JumpTo(asked);
        this.TookTheTick = true;
        Asked(where.Stopped);
    }

    /// <summary>
    /// Reads where the playback stands and writes it into the panel's own line, and shows a stop the panel
    /// has not shown yet. A frame on which nothing moved writes the same characters and allocates nothing.
    /// </summary>
    internal void ReadWhereItStands()
    {
        if (_scrubbing is not { } scrubbing)
        {
            // A program that hands in no scrubbing has a panel nothing can move: its line was written at
            // setup and a frame here does nothing at all.
            return;
        }

        var where = scrubbing.WhereItStands();
        WriteTheState(where);
        if (where.OrdersCarried != _ordersFollowed)
        {
            _ordersFollowed = where.OrdersCarried;
            this.ThePlaybackMoved = true;
        }

        if (!ReferenceEquals(where.Stopped, _stopShown))
        {
            ShowTheStop(where);
        }

        if (!ReferenceEquals(where.Failure, _failureShown))
        {
            ShowTheFailure(where);
        }
    }

    // As many characters as fit, and how many that was, as the tools' other lines are copied.
    private static int Copied(ReadOnlySpan<char> from, Span<char> into)
    {
        var length = int.Min(from.Length, into.Length);
        from[..length].CopyTo(into);
        return length;
    }

    // What a game's own call says it wrote, held to the buffer it was given: a program answering more than it
    // was given room for would otherwise leave the panel reading past what it wrote.
    private static int Written(int characters) =>
        int.Clamp(characters, 0, ToolsScreen.MostCharactersALineHolds);

    private void Answered(string answer)
    {
        this.Answer = answer;
        this.Moved = true;
    }

    // A recording opened or a tick asked for takes the stop standing as read, so the line a developer has
    // already seen is cleared rather than left over the recording or the jump that follows it. A click the
    // panel refused asks the playback for nothing, and leaves that line to be read. That stop is the one read
    // before the playback was asked: it plays on a thread of its own, so by now it may already have stopped
    // for a reason nobody has been shown.
    private void Asked(string? standing)
    {
        Answered(string.Empty);
        _stopShown = standing;
        this.Stopped = string.Empty;
    }

    // A failure is not cleared by a click, as a stop is: the playback itself clears it as it carries the
    // next order, and until then the jump a developer asked for has not been played at all.
    private void ShowTheFailure(in ScrubbedPlayback where)
    {
        _failureShown = where.Failure;
        this.Failed = where.Failure is { } why ? "The playback failed: " + why : string.Empty;
        this.Moved = true;
    }

    private void ShowTheStop(in ScrubbedPlayback where)
    {
        _stopShown = where.Stopped;
        this.Stopped = where.Stopped is { } reason
            ? string.Create(CultureInfo.InvariantCulture, $"Stopped at tick {where.StoppedAt}. {reason}")
            : string.Empty;
        this.Moved = true;
    }

    // The line the panel says, written into its own buffer with no string built: the recording's name is
    // already characters and every number formats straight into the line.
    private void WriteTheState(in ScrubbedPlayback where)
    {
        if (where.LastTick == ScrubbedPlayback.BeforeTheFirstTick)
        {
            _stateLength = Copied(NoRecordingOpen, _state);
            return;
        }

        var name = _recording.AsSpan(0, _recordingLength);
        var line = _state.AsSpan();
        int written;
        bool wrote;
        if (where.Jumping)
        {
            wrote = line.TryWrite(
                CultureInfo.InvariantCulture,
                $"Recording {name}: jumping to {where.GoingTo}, at tick {where.Tick} of {where.LastTick}",
                out written);
        }
        else if (where.Tick == ScrubbedPlayback.BeforeTheFirstTick)
        {
            wrote = line.TryWrite(
                CultureInfo.InvariantCulture,
                $"Recording {name}: before its first tick, of {where.LastTick + 1}",
                out written);
        }
        else
        {
            wrote = line.TryWrite(
                CultureInfo.InvariantCulture,
                $"Recording {name}: tick {where.Tick} of {where.LastTick}",
                out written);
        }

        // A line too long for the buffer says nothing rather than half of itself, which only a recording
        // named longer than a field holds could reach.
        _stateLength = wrote ? written : 0;
    }
}
