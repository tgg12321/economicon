// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Host;

namespace Economicon.DevTools;

/// <summary>
/// The tools' time controls over one game host: hold a run at the tick it has finished, let it go on, step it
/// one tick, and the five speeds it goes on at. Every one of them goes through the host's own speed and step
/// controls, so nothing here advances a world of its own and a held run stays held until it is let go
/// (work/m5-devtools-console/goal.md, <i>Time controls</i>). Call them between frames, on the thread that
/// owns the host.
/// </summary>
/// <remarks>
/// <b>Nothing here waits for the simulation.</b> A control is queued and left; the boundary the run reaches
/// for it is taken by <see cref="ReadWhatTheRunAnswered"/> on a later frame, the way a client driving a
/// windowed run keeps drawing while it waits (<c>src/DrivenHost/DrivenTicks.cs</c>). A frame that waited on
/// the tick in flight would stall the whole game for as long as that tick takes (CLAUDE.md: the frame never
/// waits for the sim), so <see cref="Waiting"/> is what a panel shows until the answer arrives.
/// <para>
/// One control is outstanding at a time: while the run owes an answer, another is refused rather than queued.
/// That keeps the host's own control ring to one entry of the tools', and leaves the answers of anything else
/// driving the same host (a control client's, for instance) alone, because nothing is read unless the tools
/// asked for it.
/// </para>
/// </remarks>
public sealed class TimeControls
{
    /// <summary>The slowest speed a run can be set to.</summary>
    public const int SlowestSpeed = 1;

    /// <summary>The fastest speed a run can be set to.</summary>
    public const int FastestSpeed = 5;

    /// <summary>The speed a run goes on at until something sets another: the host's own tick rate.</summary>
    public const int NormalSpeed = 3;

    // The rate that holds a run where it is, which is the host's own word for a pause.
    private const int Held = 0;

    // What each speed means in ticks a second, slowest first: a quarter of the host's own rate up to four
    // times it, doubling at every step (work/m5-devtools-console/progress.md, T4, the decision record).
    private readonly int[] _ticksPerSecond = [5, 10, 20, 40, 80];

    private readonly GameHost _host;

    // The boundary the run is held at, or -1 while it runs on its schedule, as a client driving a windowed
    // run holds it: a step counts from a boundary, so stepping is refused until a pause has named one.
    private long _pausedAt = -1;
    private int _speed = NormalSpeed;

    // What the run has been asked for and has not answered yet: a speed, a step, or nothing. Which of the
    // two it is decides which of the host's answers is read, so nothing the tools never asked for is taken.
    private bool _speedAsked;
    private bool _stepAsked;

    /// <summary>The time controls of <paramref name="host"/>, which is running at <see cref="NormalSpeed"/>.</summary>
    public TimeControls(GameHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
    }

    /// <summary>Which of <see cref="SlowestSpeed"/> to <see cref="FastestSpeed"/> the run goes on at.</summary>
    public int Speed => _speed;

    /// <summary>What that speed means in ticks a second.</summary>
    public int TicksPerSecond => _ticksPerSecond[_speed - SlowestSpeed];

    /// <summary>Whether the run is held at a tick boundary.</summary>
    public bool Paused => _pausedAt >= 0;

    /// <summary>Whether a control has been queued and the run has not answered it yet.</summary>
    public bool Waiting => _speedAsked || _stepAsked;

    /// <summary>
    /// The boundary the run was last answered at, which is the tick a panel shows. Zero until the first
    /// control is answered, which is the tick a run starts at.
    /// </summary>
    public long AnsweredAt { get; private set; }

    /// <summary>
    /// Ask the run to hold at the tick it has finished, and answer whether it was asked: a run that still
    /// owes an answer is left alone.
    /// </summary>
    public bool Pause() => QueuedASpeedOf(Held);

    /// <summary>Ask the run to go on at <see cref="Speed"/>, and answer whether it was asked.</summary>
    public bool Resume() => QueuedASpeedOf(TicksPerSecond);

    /// <summary>
    /// Ask a held run for exactly one more tick, and answer whether it was asked: a run already finishing a
    /// step is left to finish it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The run is not held at a boundary to step from.</exception>
    public bool StepOneTick()
    {
        if (_pausedAt < 0)
        {
            throw new InvalidOperationException("the run is not paused; pause it before stepping it one tick.");
        }

        if (this.Waiting)
        {
            return false;
        }

        _host.QueueStep(1);
        _stepAsked = true;
        return true;
    }

    /// <summary>
    /// Set which speed the run goes on at, and answer whether the run was asked anything for it. A held run
    /// stays held and is asked nothing: the speed is what letting it go runs it at.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="speed"/> is not one of <see cref="SlowestSpeed"/> to <see cref="FastestSpeed"/>.
    /// </exception>
    public bool ChangeSpeedTo(int speed)
    {
        if (speed is < SlowestSpeed or > FastestSpeed)
        {
            throw new ArgumentOutOfRangeException(
                nameof(speed),
                speed,
                string.Create(CultureInfo.InvariantCulture,
                    $"The tools run a world at speeds {SlowestSpeed} to {FastestSpeed}."));
        }

        if (this.Waiting)
        {
            return false;
        }

        _speed = speed;
        return _pausedAt < 0 && QueuedASpeedOf(TicksPerSecond);
    }

    /// <summary>
    /// Take whatever the run has answered the control that was queued, and answer whether an answer arrived.
    /// Call it once a frame, on the thread that owns the host; it never waits, and a frame with nothing
    /// outstanding reads nothing at all.
    /// </summary>
    public bool ReadWhatTheRunAnswered()
    {
        if (_speedAsked && _host.TryReadSpeed(out var rate, out var boundary))
        {
            _speedAsked = false;

            // What the run answered and not what was asked for: the rate it took is what says whether it is
            // held, so a control the host refused or changed cannot leave this disagreeing with the run.
            _pausedAt = rate == Held ? boundary : -1;
            this.AnsweredAt = boundary;
            return true;
        }

        if (_stepAsked && _host.TryReadStep(out var reached))
        {
            _stepAsked = false;
            _pausedAt = reached;
            this.AnsweredAt = reached;
            return true;
        }

        return false;
    }

    private bool QueuedASpeedOf(int ticksPerSecond)
    {
        if (this.Waiting)
        {
            return false;
        }

        _host.QueueSpeed(ticksPerSecond);
        _speedAsked = true;
        return true;
    }
}
