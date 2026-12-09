// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One simulated world: the unit of simulation (design section 4.1). Built by <see cref="WorldBuilder"/> from
/// modules, and owning everything its ticks touch, so many worlds run in one process sharing nothing mutable.
/// </summary>
public sealed class World
{
    private readonly Schedule _schedule;
    private readonly Invariants _invariants;
    private readonly TimeProvider _time;

    // A ring of the latest ticks' per-system times, tick-major so a tick fills one run of it in run order.
    // Taken once: a tick writes into it and never grows it, which is what the world's 0 bytes a tick needs.
    private readonly long[] _times;
    private int _nextTimedTick;

    internal World(Schedule schedule, Invariants invariants, WorldBuilder built)
    {
        _schedule = schedule;
        _invariants = invariants;
        _time = built.Time;
        TimedTickCapacity = built.TimedTickCapacity;
        CheckInterval = built.CheckInterval;
        _times = new long[schedule.Count * built.TimedTickCapacity];
        Seed = built.Seed;
        Log = built.Log;
        Metrics = built.Metrics;
        Profiler = built.Profiler;
        Entities = new EntityIdAllocator(built.MaximumLiveEntityIds);
    }

    /// <summary>The world's random root: every draw its systems take is keyed by it.</summary>
    public WorldSeed Seed { get; }

    /// <summary>The entity IDs of this world, which no other world shares.</summary>
    public EntityIdAllocator Entities { get; }

    /// <summary>The log this world's lines go to, with the tick and system of each line set by the world.</summary>
    public JsonLinesLog Log { get; }

    /// <summary>The sampler this world's metrics are recorded on.</summary>
    public MetricSampler Metrics { get; }

    /// <summary>The profiler this world's zones are recorded in.</summary>
    public Profiler Profiler { get; }

    /// <summary>
    /// Timestamp units per second of the clock the host handed in: what turns the world's own times into
    /// seconds.
    /// </summary>
    public long TimestampFrequency => _time.TimestampFrequency;

    /// <summary>
    /// The number of the tick <see cref="Advance"/> runs next, which is also how many ticks this world has
    /// run: 0 for a world that has not advanced.
    /// </summary>
    public long Tick { get; private set; }

    /// <summary>How many systems the world's ticks run.</summary>
    public int SystemCount => _schedule.Count;

    /// <summary>
    /// The ID of the system a tick runs <paramref name="order"/>th, so what the world will do can be read
    /// off the world itself rather than watched happening.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="SystemCount"/>.
    /// </exception>
    public NamespacedId GetSystem(int order) => _schedule.IdAt(InRunOrder(order));

    /// <summary>The phase of the system a tick runs <paramref name="order"/>th.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="SystemCount"/>.
    /// </exception>
    public SystemPhase GetPhase(int order) => _schedule.PhaseAt(InRunOrder(order));

    /// <summary>
    /// How many ticks apart the world checks its invariants, as it was built: every tick at 1, every seventh
    /// at 7, and never at 0.
    /// </summary>
    public int CheckInterval { get; }

    /// <summary>How many invariants the world checks: every one any of its modules registered.</summary>
    public int InvariantCount => _invariants.Count;

    /// <summary>
    /// The invariant the world checks <paramref name="order"/>th, with the module that registered it, so
    /// what a world holds itself to can be read off the world rather than found in a failure.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="InvariantCount"/>.
    /// </exception>
    public RegisteredInvariant GetInvariant(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, _invariants.Count);
        return new RegisteredInvariant(_invariants.IdAt(order), _invariants.ModuleAt(order));
    }

    /// <summary>How many of the latest ticks the world keeps every system's time for.</summary>
    public int TimedTickCapacity { get; }

    /// <summary>
    /// How many ticks' times the world holds right now: every tick it has run, up to
    /// <see cref="TimedTickCapacity"/>, after which each tick overwrites the oldest one held.
    /// </summary>
    public int TimedTickCount => Tick < TimedTickCapacity ? (int)Tick : TimedTickCapacity;

    /// <summary>
    /// What the system a tick runs <paramref name="order"/>th took on <paramref name="timedTick"/>, counted
    /// from the oldest tick still held, in timestamp units of the clock the host handed in
    /// (<see cref="TimestampFrequency"/>). Every tick times every system, whatever the profiler is doing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is not under <see cref="SystemCount"/>, or <paramref name="timedTick"/> is
    /// not under <see cref="TimedTickCount"/>.
    /// </exception>
    public long GetSystemTime(int order, int timedTick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(timedTick);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(timedTick, TimedTickCount);

        var at = InRunOrder(order);
        var oldest = Tick < TimedTickCapacity ? 0 : _nextTimedTick;
        var slot = (oldest + timedTick) % TimedTickCapacity;
        return _times[(slot * _schedule.Count) + at];
    }

    /// <summary>
    /// Runs one tick: the six phases in their fixed order, and the systems of each phase one after another,
    /// all on the thread that called this. Every line a system writes carries this tick and that system's ID.
    /// The tick ends by closing the tick on the world's metrics, so what any phase recorded is in that tick's
    /// sample (design section 4.4). Every <see cref="CheckInterval"/>th tick is checked against the world's
    /// invariants before that sample.
    /// </summary>
    /// <exception cref="InvariantFailedException">
    /// This tick broke rules its modules gave the world, or, while the world is checking its rules, a system
    /// or an invariant could not hold one of its numbers. The tick is not finished: the world's
    /// <see cref="Tick"/> still names it.
    /// </exception>
    /// <exception cref="OverflowException">
    /// A system could not hold one of its numbers and the world checks no rules, so there was no rule to
    /// report it as broken. It never wraps either way (docs/design, section 5).
    /// </exception>
    /// <exception cref="InvariantThrewException">An invariant threw instead of reporting a broken rule.</exception>
    public void Advance()
    {
        var tick = Tick;
        RunSystems(tick, _nextTimedTick * _schedule.Count);

        // A line written between two ticks belongs to no system, so the tick takes its system back off the log.
        Log.System = "";

        // After the tick's last system and before its metric sample: an invariant sees everything every phase
        // of this tick wrote, the check's own time lands in no system's measured time, and a tick that broke a
        // rule publishes no sample, because it has not finished (T1's decision record). A world with checks
        // off pays the one comparison that short-circuits here.
        if (CheckInterval > 0 && tick % CheckInterval == 0)
        {
            _invariants.Check(tick);
        }

        Metrics.Sample(tick);
        _nextTimedTick = _nextTimedTick + 1 == TimedTickCapacity ? 0 : _nextTimedTick + 1;
        Tick = tick + 1;
    }

    // Every system of the tick in run order, each timed and logged under its own ID, writing its time into
    // the tick's run of the ring at slot.
    private void RunSystems(long tick, int slot)
    {
        // One reading before the first system and one after each: a system's time is the span between the two
        // readings around it, so a tick reads the clock once per system instead of twice.
        var boundary = _time.GetTimestamp();
        for (var order = 0; order < _schedule.Count; order++)
        {
            var name = _schedule.NameAt(order);
            Log.Tick = tick;
            Log.System = name;
            var context = new SystemContext(tick, Seed, _schedule.IdAt(order));

            // The tick's boundary with a module's own code, where a number it could not hold becomes the
            // engine's own rule broken rather than an engine error. The filter is what keeps a world that
            // checks no rules paying nothing: with checks off the handler never runs, so the overflow leaves
            // Advance as it did before this goal (work/m2-invariants-bundles/progress.md, T1).
            try
            {
                using (Profiler.OpenZone(name))
                {
                    _schedule.SystemAt(order).Run(in context);
                }
            }
            catch (OverflowException overflowed) when (CheckInterval > 0)
            {
                throw InvariantFailedException.OverflowedIn(
                    _schedule.IdAt(order), _schedule.ModuleAt(order), tick, overflowed);
            }

            var closed = _time.GetTimestamp();
            _times[slot + order] = closed - boundary;
            boundary = closed;
        }
    }

    private int InRunOrder(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, _schedule.Count);
        return order;
    }
}
