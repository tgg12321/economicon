// SPDX-License-Identifier: AGPL-3.0-only

namespace SampleScene.Run;

/// <summary>
/// The clock a capture hands the simulation so that the picture shows the tick that was asked for: time runs
/// freely while the next tick to run is still at or before the target, and stands still once the session has
/// passed it, which leaves the simulation stopped on the target's publication however long the frames take.
/// </summary>
/// <remarks>
/// Only the simulation's own thread reads this (<c>SimulationDriver</c> keeps its clock to that thread), and
/// it is given the session's tick from inside the builder that runs before that thread starts, so neither
/// field is shared. The host's own tick cannot be used instead: it reads zero until the driver's constructor
/// has returned, by which time the thread has already run ticks.
/// </remarks>
internal sealed class CaptureClock(long target) : TimeProvider
{
    // Longer than the longest interval the driver waits out (its slowest speed is ten ticks a second), so one
    // read of the clock is always enough for the next tick to be due.
    private const long StepMilliseconds = 1000;

    private Func<long>? _nextTick;
    private long _now;

    public override long TimestampFrequency => 1000;

    /// <summary>Follows the session's own next tick, which is what decides when time stops.</summary>
    internal void Follows(Func<long> nextTick) => _nextTick = nextTick;

    public override long GetTimestamp() =>
        _nextTick is { } next && next() > target ? _now : _now += StepMilliseconds;
}
