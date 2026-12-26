// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.DevTools.Tests;

/// <summary>
/// A stand-in for the replay scrubbing a game's own program hands the tools: it remembers what the panel
/// asked of it and answers wherever the test puts the playback. The panel's own sentences and refusals are
/// tested against this; that the engine's real playback answers these three calls is proved over a recording
/// and a host of its own (<c>tests/Economicon.Persistence.Tests/ScrubbedRecordingInTheToolsTests.cs</c>).
/// </summary>
internal sealed class ScrubbingStandIn
{
    /// <summary>The last tick the recording this stands in for holds.</summary>
    internal const long TheRecordingsLastTick = 9_999;

    /// <summary>
    /// Why the world this playback holds takes no command, as the engine's own playback says it
    /// (<c>ReplayScrub.TakesNoCommand</c>). A program that hands the tools any scrubbing at all has a host
    /// whose simulation is a playback, so it stands whether a recording is open or not.
    /// </summary>
    internal const string WhyNoCommandIsTaken =
        "A recording is being played back, and a playback plays the commands the recording logged and "
        + "nothing else.";

    internal ScrubbingStandIn() =>
        this.Scrubbing = new ReplayScrubbing
        {
            Open = this.OpenTheRecording,
            JumpTo = this.JumpTo,
            WhereItStands = () => this.Where,
        };

    /// <summary>What a game's program hands the tools, wired to this stand-in.</summary>
    internal ReplayScrubbing Scrubbing { get; }

    /// <summary>Where the playback stands, which a test puts wherever it needs it.</summary>
    internal ScrubbedPlayback Where { get; set; } = NoRecordingOpen;

    /// <summary>Why this program cannot open the recording asked for, or null while it opens any.</summary>
    internal string? WhyItCannotOpen { get; set; }

    /// <summary>The name of the recording the panel last asked for, or null while it has asked for none.</summary>
    internal string? Asked { get; private set; }

    /// <summary>
    /// What the playback stops for before the call that asked it returns, or null while nothing stops it: the
    /// engine's own plays on a thread of its own, which may be done before the panel's thread runs again.
    /// </summary>
    internal string? StopsAtOnceFor { get; set; }

    /// <summary>Every tick the panel has asked the playback to jump to, in order.</summary>
    internal List<long> Jumps { get; } = [];

    private static ScrubbedPlayback NoRecordingOpen => new()
    {
        Tick = ScrubbedPlayback.BeforeTheFirstTick,
        LastTick = ScrubbedPlayback.BeforeTheFirstTick,
        GoingTo = ScrubbedPlayback.BeforeTheFirstTick,
        Jumping = false,
        OrdersCarried = 0,
        Stopped = null,
        StoppedAt = ScrubbedPlayback.BeforeTheFirstTick,
        Failure = null,
        TakesNoCommand = WhyNoCommandIsTaken,
    };

    private int OpenTheRecording(ReadOnlySpan<char> named, Span<char> answer)
    {
        this.Asked = new string(named);
        if (this.WhyItCannotOpen is not { } why)
        {
            // The stop standing is left exactly as it is: the engine's own playback clears it on the thread
            // that plays, some frames after the order, so a panel that waited for that would show the old
            // stop over the new recording (ReplayScrub.Stop).
            this.Where = this.Where with
            {
                Tick = ScrubbedPlayback.BeforeTheFirstTick,
                GoingTo = ScrubbedPlayback.BeforeTheFirstTick,
                Jumping = false,
                LastTick = TheRecordingsLastTick,
                Stopped = this.StopsAtOnceFor ?? this.Where.Stopped,
            };
            return 0;
        }

        why.CopyTo(answer);
        return why.Length;
    }

    private void JumpTo(long tick)
    {
        this.Jumps.Add(tick);

        // As above: a jump leaves whatever stopped the playback standing until the thread that plays it
        // carries the order, so what clears the panel's line is the panel.
        this.Where = this.Where with
        {
            Tick = tick,
            GoingTo = tick,
            Stopped = this.StopsAtOnceFor ?? this.Where.Stopped,
        };
    }
}
