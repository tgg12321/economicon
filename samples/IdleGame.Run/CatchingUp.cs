// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Host;

namespace IdleGame.Run;

/// <summary>
/// Running the ticks a saved game missed while it was put down, off the thread that draws. The thread that
/// draws asks for a slice of ticks and comes back for the answer a frame later; the simulation's own thread
/// runs them, as it runs every other tick of this game, so a frame never waits for a catch-up and the game
/// goes on being drawn while it runs.
/// </summary>
/// <remarks>
/// <para>
/// The schedule is paused while a catch-up runs and started again when it ends, so the only ticks that run
/// are the ones the game really missed: a catch-up with the clock still running beside it would carry the
/// game past the time away and no count of it would be exact.
/// </para>
/// <para>
/// A slice is a whole number of ticks the simulation runs to its end, so a catch-up stopped part way leaves
/// the world on a tick boundary, which is where a save may be taken at all. The ticks it never ran stay in
/// its count, so a run says what it missed, what it ran and what is left.
/// </para>
/// </remarks>
internal sealed class CatchingUp
{
    /// <summary>
    /// How many ticks the simulation is asked for at a time. Two hundred, which at the measured cost of a
    /// tick of this game at its normal size (about 135 microseconds, work/m7-idle-rules/progress.md) is
    /// about 27 milliseconds: long enough that the simulation's thread is never left waiting between slices
    /// however fast the frames come, and short enough that a stop lands within a few frames.
    /// </summary>
    public const int TicksPerSlice = 200;

    /// <summary>The schedule the host runs on while a catch-up is going: none of its own.</summary>
    private const int PausedSchedule = 0;

    private readonly GameHost _host;
    private readonly long _ticksMissed;

    // All five are the frame thread's alone: it asks for every slice and collects every answer.
    private long _ticksRun;
    private int _slicesRun;
    private long _sliceAsked;
    private bool _stopped;
    private bool _schedulePaused;

    /// <summary>
    /// Catches <paramref name="host"/> up on <paramref name="ticksMissed"/> ticks and pauses its schedule
    /// until it has. Built on the thread that draws, as soon as the simulation has started, so no tick of
    /// the schedule's own runs before the ticks the game missed.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="host"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="ticksMissed"/> is not positive.</exception>
    public CatchingUp(GameHost host, long ticksMissed)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ticksMissed);
        _host = host;
        _ticksMissed = ticksMissed;
        host.QueueSpeed(PausedSchedule);
        _schedulePaused = true;
    }

    /// <summary>How far the catch-up has got: the ticks run of the ticks missed, and the slices it took.</summary>
    public CatchUpProgress Progress => new(_ticksRun, _ticksMissed, _slicesRun);

    /// <summary>Whether the catch-up was asked to stop before it had run every tick the game missed.</summary>
    public bool Stopped => _stopped;

    /// <summary>
    /// Whether a tick of the catch-up is still to run or to finish. False means the world stands on a whole
    /// tick with nothing of the catch-up outstanding, which is where a save of it may be taken.
    /// </summary>
    public bool Running => _sliceAsked > 0 || (!_stopped && _ticksRun < _ticksMissed);

    /// <summary>
    /// Collects the slice the simulation has finished and asks for the next, or starts the game playing
    /// again where there is no next. Called on the thread that draws, once a frame: it waits for nothing and
    /// runs no tick itself.
    /// </summary>
    public void CarryOn()
    {
        // A window closed from outside stops the simulation, which takes no further slice and no speed: the
        // frame loop leaves on this frame and whatever the catch-up had run stands.
        if (_host.StopRequested)
        {
            return;
        }

        if (_sliceAsked > 0)
        {
            if (!_host.TryReadStep(out _))
            {
                return;
            }

            _ticksRun += _sliceAsked;
            _slicesRun++;
            _sliceAsked = 0;
        }

        if (_stopped || _ticksRun == _ticksMissed)
        {
            LetTheGamePlayOn();
            return;
        }

        // The last slice is shortened to what is left: a catch-up never runs a tick more than was missed.
        var left = _ticksMissed - _ticksRun;
        _sliceAsked = left < TicksPerSlice ? left : TicksPerSlice;
        _host.QueueStep(_sliceAsked);
    }

    /// <summary>
    /// Asks the catch-up to stop. The slice already asked for runs to its end, so the world is left on a
    /// whole tick, and the ticks that were never run stay in the count. Called on the thread that draws.
    /// </summary>
    /// <remarks>
    /// A catch-up that has nothing left to run is not stopped by this: it ran every tick the game missed, and
    /// a run that reported itself as stopped would tell a player and an agent that it had been cut short. The
    /// button a press comes from is on screen for as long as the game is (work/m7-idle-game/plan.json, T13).
    /// </remarks>
    public void Stop() => _stopped = this.Running;

    // The game's own rate again, once and not every frame: the schedule was paused for the catch-up alone.
    private void LetTheGamePlayOn()
    {
        if (!_schedulePaused)
        {
            return;
        }

        _host.QueueSpeed(TimeAway.TicksPerSecond);
        _schedulePaused = false;
    }
}
