// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// What a game host asks of a playback: the members a game's own program wires its session port's delegates
/// to, so that a host whose simulation is a recording plays, holds and steps it with the time controls it
/// already has, answers its state hash and its state queries from the world the playback holds, and refuses
/// every command submitted to it (work/m5-replay-scrubber/plan.json, T3).
/// </summary>
/// <remarks>
/// Every member here is called on the host's own simulation thread, between two of its ticks, and takes the
/// gate the world is touched under. None of them is on the frame path: a frame reads the published progress
/// and the stop, which take no gate at all.
/// </remarks>
public sealed partial class ReplayScrub
{
    /// <summary>
    /// What a command submitted to a playback is answered with instead of the tick it would have applied at:
    /// no tick, because it never applies.
    /// </summary>
    public const long NoTickOfItsOwn = -1;

    /// <summary>
    /// Why the world a playback holds takes no command of its own, whoever gives it: a screen's button, a
    /// tunables panel's set or a typed console line. Whatever refuses such a command before it is given -
    /// the tools' own panel, a console over the run (<c>DeveloperConsole</c>) - says this, so the reason a
    /// developer reads is the playback's own wherever it is shown (work/m5-replay-scrubber/plan.json, T6).
    /// </summary>
    public const string TakesNoCommand =
        "A recording is being played back, and a playback plays the commands the recording logged and "
        + "nothing else.";

    /// <summary>
    /// The recording's next tick to play, which is the tick a host whose simulation is this playback
    /// publishes as its own: a host's tick is the one it runs next.
    /// </summary>
    public long NextTick => Tick + 1;

    /// <summary>How many commands submitted to this playback have been refused.</summary>
    public int CommandsRefused => Volatile.Read(ref _commandsRefused);

    /// <summary>
    /// Why the last command submitted to this playback was refused, naming it, or null while none has been.
    /// </summary>
    public string? CommandRefusal => Volatile.Read(ref _commandRefusal);

    /// <summary>
    /// Plays the recording's next tick, for a host whose simulation is this playback, and answers whether the
    /// host may close a tick. False while a jump is running, which is the host waiting its turn as it waits
    /// for any session whose next tick is not ready yet.
    /// </summary>
    /// <remarks>
    /// True without playing anything once there is nothing left to play - a stop standing, the recording's
    /// last tick reached, or no recording open - and the tick then stays where it is. The host goes on
    /// answering the controls it is given, where refusing for ever would leave a step the tools asked for
    /// unanswered and the tools waiting on it.
    /// </remarks>
    public bool TryPlayTheNextTick()
    {
        AtTheGate();
        lock (_gate)
        {
            ThroughTheGate();
            if (_carried != _ordered)
            {
                return false;
            }

            if (_run is not { } run || _stop is not null || run.FirstDifference is not null
                || run.World.Tick >= run.Ticks)
            {
                return true;
            }

            if (PlayedOneTick(run) && run.FirstDifference is { } difference)
            {
                TheStop(ReplayScrubStop.Of(difference));
            }

            return true;
        }
    }

    /// <summary>
    /// The state of the world the playback holds as one number, taken between two of its ticks; 0 while no
    /// recording is open. At a tick whose state the recording checkpointed it is the hash the recording holds
    /// there, which is what makes a jump's landing checkable from a host.
    /// </summary>
    /// <remarks>
    /// A host reads the tick an answer is of beside the hash and not in the same breath, so a hash taken while
    /// a jump is running can be published beside a tick the jump reached after it. A playback a person is
    /// scrubbing is held while they read it, where the two agree; a jump's own landing is what
    /// <see cref="CheckpointTheTrailEndsAt"/> and <see cref="HashThere"/> state exactly.
    /// </remarks>
    public ulong StateHashNow()
    {
        AtTheGate();
        lock (_gate)
        {
            ThroughTheGate();
            return _run is { } run ? run.World.StateHashNow() : 0;
        }
    }

    /// <summary>
    /// Writes the world the playback holds as JSON, between two of its ticks, for a host answering a state
    /// query of its own (<c>econ inspect</c>'s shapes, over a replayed world).
    /// </summary>
    /// <exception cref="ArgumentException">
    /// No recording is open, or the world cannot answer that query. A host turns this into a refusal its
    /// caller reads back, which is how a query a world cannot answer is refused; anything else would fault the
    /// simulation over a recording that has not finished opening.
    /// </exception>
    public void WriteTheState(StateQuery query, StatePage page, Stream output)
    {
        AtTheGate();
        lock (_gate)
        {
            ThroughTheGate();
            if (_run is not { } run)
            {
                throw new ArgumentException("No recording is open to answer a state query.", nameof(query));
            }

            WorldStateJson.Write(run.World, query, page, output);
        }
    }

    /// <summary>
    /// Refuses a command of <paramref name="type"/> submitted to this playback, and answers
    /// <see cref="NoTickOfItsOwn"/>. The refusal is kept for a caller to read
    /// (<see cref="CommandRefusal"/>), because a command is submitted between frames and answered on the
    /// host's own thread, so whoever submitted it is not there to be told.
    /// </summary>
    public long RefuseACommand(NamespacedId type)
    {
        Volatile.Write(
            ref _commandRefusal,
            $"The command '{type}' did not reach the world. {TakesNoCommand}");
        _ = Interlocked.Increment(ref _commandsRefused);
        return NoTickOfItsOwn;
    }
}
