// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.DevTools;

/// <summary>
/// Where the playback a game is scrubbing stands, as the tools' scrubber panel reads it on every frame. A
/// value and not an object, so the frame that draws a jump's progress allocates nothing and waits for
/// nothing: a game's own program reads these off its playback, which publishes them for exactly that.
/// </summary>
public readonly record struct ScrubbedPlayback
{
    /// <summary>
    /// What <see cref="Tick"/> says while the playback stands before the first tick of its recording, and
    /// what <see cref="LastTick"/> says while no recording is open at all. The same number the engine's own
    /// playback publishes (<c>ReplayScrub.BeforeTheFirstTick</c>), which this seam cannot name: no
    /// presentation assembly reaches one.
    /// </summary>
    public const long BeforeTheFirstTick = -1;

    /// <summary>
    /// The last tick of the recording the playback has played, whose state its world now holds, or
    /// <see cref="BeforeTheFirstTick"/> while it stands before the first. It moves as a jump plays, so a
    /// panel reading it every frame shows that jump's progress.
    /// </summary>
    public required long Tick { get; init; }

    /// <summary>
    /// The last tick the recording holds, which is the furthest a jump may ask for, or
    /// <see cref="BeforeTheFirstTick"/> while no recording is open.
    /// </summary>
    public required long LastTick { get; init; }

    /// <summary>The tick a jump in progress is heading for, which a jump that has landed stands at.</summary>
    public required long GoingTo { get; init; }

    /// <summary>Whether an order the playback was given has still to be carried.</summary>
    public required bool Jumping { get; init; }

    /// <summary>
    /// How many orders the playback has carried, which only ever grows (<c>ReplayScrub.OrdersCarried</c>).
    /// The tools follow the world a jump left behind with this: a screen reading it twice and finding it
    /// larger knows the playback has been replayed somewhere else since, and that whatever it is showing of
    /// the world is of a tick the playback has left.
    /// </summary>
    public required long OrdersCarried { get; init; }

    /// <summary>
    /// Why the world this playback holds takes no command of its own - what a set or a line that would
    /// change it is refused with (<c>ReplayScrub.TakesNoCommand</c>) - or null where the program handing
    /// this in holds no playback. It stands whether a recording is open or not: a host whose simulation is
    /// a playback plays the commands a recording logged and nothing else, so there is never a moment at
    /// which a command of the tools' would reach it.
    /// </summary>
    public required string? TakesNoCommand { get; init; }

    /// <summary>
    /// Why the playback stopped short of the tick it was asked for - a state that differs from the
    /// recording's, a recording made on something this build is not, or a recorded content reload - or null
    /// while nothing stopped it.
    /// </summary>
    public required string? Stopped { get; init; }

    /// <summary>
    /// The tick that stop is at, or <see cref="BeforeTheFirstTick"/> where the recording was refused before
    /// a tick of it ran.
    /// </summary>
    public required long StoppedAt { get; init; }

    /// <summary>
    /// What the playback's own thread failed a jump with (<c>ReplayScrub.WhyItFailed</c>), or null while
    /// nothing failed it. A jump fails where it plays and not where it was asked for, so a playback standing
    /// stuck would say nothing at all without this: the panel shows it as it shows a stop
    /// (.claude/rules/visibility.md).
    /// </summary>
    public required string? Failure { get; init; }
}
