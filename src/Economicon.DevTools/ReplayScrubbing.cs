// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.DevTools;

/// <summary>
/// What a game's own program hands the tools so that their scrubber panel can drive the recording its host is
/// playing: open one, move it to a tick, and read where it stands. A program that composes the tools without
/// this has the panel but nothing to scrub, and says so.
/// </summary>
/// <remarks>
/// The engine's own playback is a simulation-side type and no presentation assembly reaches one
/// (<c>tests/Economicon.Quality.Tests/PresentationArchitectureTests</c>), so the panel reaches it through
/// these three calls, exactly as the console and the tunables panel reach a game's own through theirs. The
/// program that wires its host's session to a playback (<c>ReplayScrub</c>) wires these to the same one.
/// <para>
/// All three are called between frames, on the thread that owns the tools, and none of them may wait for a
/// tick: opening and jumping are asked for and left, and <see cref="WhereItStands"/> is read once a frame.
/// </para>
/// </remarks>
public sealed record ReplayScrubbing
{
    /// <summary>Opens the recording a developer named in the panel.</summary>
    public required RecordingToScrub Open { get; init; }

    /// <summary>
    /// Moves the playback to that tick of the recording open, forward or backward, abandoning any jump in
    /// progress. It returns without waiting for the re-simulation, and the panel shows its progress from
    /// <see cref="WhereItStands"/>. The panel asks only for a tick the recording holds.
    /// </summary>
    public required Action<long> JumpTo { get; init; }

    /// <summary>Where the playback stands now, which the panel reads once a frame.</summary>
    public required Func<ScrubbedPlayback> WhereItStands { get; init; }
}
