// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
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

    // How long a control is given to be answered before it is refused. The simulation thread answers at its
    // next tick boundary, which at the slowest speed is a fifth of a second away; a run that answers nothing
    // at all has faulted or stopped, and saying so beats waiting on it for ever. The same patience a client
    // driving a windowed run is given (src/DrivenHost/DrivenTicks.cs).
    private const int PatienceSeconds = 5;

    // What each speed means in ticks a second, slowest first: a quarter of the host's own rate up to four
    // times it, doubling at every step (work/m5-devtools-console/progress.md, T4, the decision record).
    private readonly int[] _ticksPerSecond = [5, 10, 20, 40, 80];

    private readonly GameHost _host;

    // The boundary the run is held at, or -1 while it runs on its schedule, as a client driving a windowed
    // run holds it: a step counts from a boundary, so stepping is refused until a pause has named one.
    private long _pausedAt = -1;
    private int _speed = NormalSpeed;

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

    /// <summary>Hold the run at the tick it has finished and answer that tick.</summary>
    public long Pause()
    {
        _host.QueueSpeed(Held);
        _pausedAt = SpeedAnswered("held");
        return _pausedAt;
    }

    /// <summary>Let the run go on at <see cref="Speed"/> and answer the tick it was let go from.</summary>
    public long Resume()
    {
        _host.QueueSpeed(TicksPerSecond);
        var released = SpeedAnswered("let go");
        _pausedAt = -1;
        return released;
    }

    /// <summary>Run exactly one tick of a held run and answer the tick it reached, still held.</summary>
    /// <exception cref="InvalidOperationException">The run is not held at a boundary to step from.</exception>
    public long StepOneTick()
    {
        if (_pausedAt < 0)
        {
            throw new InvalidOperationException("the run is not paused; pause it before stepping it one tick.");
        }

        _host.QueueStep(1);
        var asked = Stopwatch.GetTimestamp();
        var waiting = default(SpinWait);
        long reached;
        while (!_host.TryReadStep(out reached))
        {
            RefuseARunThatNever(asked, "finished the step");
            waiting.SpinOnce();
        }

        _pausedAt = reached;
        return reached;
    }

    /// <summary>
    /// Set which speed the run goes on at and answer the tick it is at. A held run stays held: the speed is
    /// what letting it go runs it at.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="speed"/> is not one of <see cref="SlowestSpeed"/> to <see cref="FastestSpeed"/>.
    /// </exception>
    public long ChangeSpeedTo(int speed)
    {
        if (speed is < SlowestSpeed or > FastestSpeed)
        {
            throw new ArgumentOutOfRangeException(
                nameof(speed),
                speed,
                string.Create(CultureInfo.InvariantCulture,
                    $"The tools run a world at speeds {SlowestSpeed} to {FastestSpeed}."));
        }

        _speed = speed;
        if (_pausedAt >= 0)
        {
            return _pausedAt;
        }

        _host.QueueSpeed(TicksPerSecond);
        return SpeedAnswered("taken the speed");
    }

    private long SpeedAnswered(string what)
    {
        var asked = Stopwatch.GetTimestamp();

        // The simulation thread answers between ticks, so a wait here has nothing to do but let it get there.
        // SpinWait spins first and sleeps once waiting goes on, which is what keeps the answer quick without
        // holding a core the simulation itself may be waiting for on a busy machine (CLAUDE.md: the owner
        // plays a game while this runs).
        var waiting = default(SpinWait);
        long boundary;
        while (!_host.TryReadSpeed(out _, out boundary))
        {
            RefuseARunThatNever(asked, what);
            waiting.SpinOnce();
        }

        return boundary;
    }

    private static void RefuseARunThatNever(long since, string what)
    {
        if (Stopwatch.GetElapsedTime(since) > TimeSpan.FromSeconds(PatienceSeconds))
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"the run never {what}: it answered nothing for {PatienceSeconds} seconds."));
        }
    }
}
