// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;

namespace Economicon.Samples;

/// <summary>
/// The clock a capture hands the simulation so that the picture shows the tick that was asked for: time runs
/// freely while the next tick to run is still at or before the target, and stands still once the session has
/// passed it, which leaves the simulation stopped on the target's publication however long the frames take.
/// </summary>
/// <remarks>
/// Only the simulation's own thread reads the time (<c>SimulationDriver</c> keeps its clock to that thread),
/// and it is given the session's tick from inside the builder that runs before that thread starts, so the
/// only fields two threads touch are the target a capture may move on and the moment the run was handed back
/// to real time, both written and read as volatiles. The host's own tick cannot be used instead: it reads
/// zero until the driver's constructor has returned, by which time the thread has already run ticks.
/// <para>
/// Compiled into each sample program that captures rather than shared as an assembly, the way
/// <see cref="GlyphWorkThread"/> and the control wiring under <c>src/DrivenHost</c> are: the two programs are
/// compositions of their own and nothing outside them consumes this.
/// </para>
/// </remarks>
internal sealed class CaptureClock(long target) : TimeProvider
{
    // Longer than the longest interval the driver waits out (its slowest speed is ten ticks a second), so one
    // read of the clock is always enough for the next tick to be due.
    private const long StepMilliseconds = 1000;

    private Func<long>? _nextTick;
    private long _now;
    private long _target = target;

    // The real moment the run was handed back, or -1 while this clock still decides when time moves.
    private long _handedBackAt = -1;

    public override long TimestampFrequency => 1000;

    /// <summary>Follows the session's own next tick, which is what decides when time stops.</summary>
    internal void Follows(Func<long> nextTick) => _nextTick = nextTick;

    /// <summary>
    /// Lets time run on to a later tick, so a capture that has to see what a command it submitted did can
    /// stop on that command's own tick instead of the one it asked for.
    /// </summary>
    internal void RunOnTo(long tick) => Volatile.Write(ref _target, tick);

    /// <summary>
    /// Hands the run back to real time, going on from where the hold left it, so a resumed run advances at
    /// the speed it was queued at instead of as fast as the processor allows. No target can hold it again:
    /// a run a client released is the client's to pause, and pausing is a speed, not a clock.
    /// </summary>
    internal void RunsOnRealTime() => Volatile.Write(ref _handedBackAt, Stopwatch.GetTimestamp());

    public override long GetTimestamp()
    {
        // A run handed back carries on from the time the hold had reached, so the deadlines the driver is
        // already waiting on never move backwards.
        var handedBack = Volatile.Read(ref _handedBackAt);
        return handedBack >= 0
            ? _now + (long)Stopwatch.GetElapsedTime(handedBack).TotalMilliseconds
            : _nextTick is { } next && next() > Volatile.Read(ref _target) ? _now : _now += StepMilliseconds;
    }
}
