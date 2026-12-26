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

    /// <summary>Every tick the panel has asked the playback to jump to, in order.</summary>
    internal List<long> Jumps { get; } = [];

    private static ScrubbedPlayback NoRecordingOpen => new()
    {
        Tick = ScrubbedPlayback.BeforeTheFirstTick,
        LastTick = ScrubbedPlayback.BeforeTheFirstTick,
        GoingTo = ScrubbedPlayback.BeforeTheFirstTick,
        Jumping = false,
        Stopped = null,
        StoppedAt = ScrubbedPlayback.BeforeTheFirstTick,
    };

    private int OpenTheRecording(ReadOnlySpan<char> named, Span<char> answer)
    {
        this.Asked = new string(named);
        if (this.WhyItCannotOpen is not { } why)
        {
            this.Where = NoRecordingOpen with { LastTick = TheRecordingsLastTick };
            return 0;
        }

        why.CopyTo(answer);
        return why.Length;
    }

    private void JumpTo(long tick)
    {
        this.Jumps.Add(tick);
        this.Where = this.Where with { Tick = tick, GoingTo = tick, Stopped = null };
    }
}
