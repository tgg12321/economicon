// SPDX-License-Identifier: AGPL-3.0-only

namespace SampleScene.Run;

/// <summary>
/// The clock a capture hands the simulation so that the picture shows the tick that was asked for: time runs
/// freely while the next tick to run is still at or before the target, and stands still once the session has
/// passed it, which leaves the simulation stopped on the target's publication however long the frames take.
/// </summary>
/// <remarks>
/// Only the simulation's own thread reads the time (<c>SimulationDriver</c> keeps its clock to that thread),
/// and it is given the session's tick from inside the builder that runs before that thread starts, so the
/// only field two threads touch is the target a capture may move on, which is written and read as a volatile.
/// The host's own tick cannot be used instead: it reads zero until the driver's constructor has returned, by
/// which time the thread has already run ticks.
/// </remarks>
internal sealed class CaptureClock(long target) : TimeProvider
{
    // Longer than the longest interval the driver waits out (its slowest speed is ten ticks a second), so one
    // read of the clock is always enough for the next tick to be due.
    private const long StepMilliseconds = 1000;

    private Func<long>? _nextTick;
    private long _now;
    private long _target = target;

    public override long TimestampFrequency => 1000;

    /// <summary>Follows the session's own next tick, which is what decides when time stops.</summary>
    internal void Follows(Func<long> nextTick) => _nextTick = nextTick;

    /// <summary>
    /// Lets time run on to a later tick, so a capture that has to see what a command it submitted did can
    /// stop on that command's own tick instead of the one it asked for.
    /// </summary>
    internal void RunOnTo(long tick) => Volatile.Write(ref _target, tick);

    public override long GetTimestamp() =>
        _nextTick is { } next && next() > Volatile.Read(ref _target) ? _now : _now += StepMilliseconds;
}
