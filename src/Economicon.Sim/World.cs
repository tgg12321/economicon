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
    private readonly TimeProvider _time;

    internal World(Schedule schedule, WorldBuilder built)
    {
        _schedule = schedule;
        _time = built.Time;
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
    /// Runs one tick: the six phases in their fixed order, and the systems of each phase one after another,
    /// all on the thread that called this. Every line a system writes carries this tick and that system's ID.
    /// The tick ends by closing the tick on the world's metrics, so what any phase recorded is in that tick's
    /// sample (design section 4.4).
    /// </summary>
    public void Advance()
    {
        var tick = Tick;
        for (var order = 0; order < _schedule.Count; order++)
        {
            Log.Tick = tick;
            Log.System = _schedule.NameAt(order);
            var context = new SystemContext(tick, Seed, _schedule.IdAt(order));
            _schedule.SystemAt(order).Run(in context);
        }

        // A line written between two ticks belongs to no system, so the tick takes its system back off the log.
        Log.System = "";
        Metrics.Sample(tick);
        Tick = tick + 1;
    }

    private int InRunOrder(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, _schedule.Count);
        return order;
    }
}
