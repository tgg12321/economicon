// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Sim;

/// <summary>
/// One simulated world: the unit of simulation (design section 4.1). Built by <see cref="WorldBuilder"/> from
/// modules, and owning everything its ticks touch, so many worlds run in one process sharing nothing mutable.
/// </summary>
public sealed class World
{
    private readonly Schedule _schedule;
    private readonly WorldStores _stores;
    private readonly SystemStoreAccess _access;
    private readonly TimeProvider _time;
    private readonly JobScheduler _jobs;
    private readonly EntityCommands _commands;

    // A ring of the latest ticks' per-system times, tick-major so a tick fills one run of it in run order.
    // Taken once: a tick writes into it and never grows it, which is what the world's 0 bytes a tick needs.
    private readonly long[] _times;
    private int _nextTimedTick;

    internal World(
        Schedule schedule,
        WorldStores stores,
        SystemStoreAccess access,
        EntityTables entities,
        EntityIdStore entityIds,
        WorldBuilder built)
    {
        _schedule = schedule;
        _stores = stores;
        _access = access;
        _time = built.Time;
        _jobs = built.Jobs;
        ChunkSize = built.ChunkSize;
        TimedTickCapacity = built.TimedTickCapacity;
        _times = new long[schedule.Count * built.TimedTickCapacity];
        Seed = built.Seed;
        Log = built.Log;
        Metrics = built.Metrics;
        Profiler = built.Profiler;
        Entities = entityIds.Ids;
        EntityTables = entities;
        _commands = new EntityCommands(
            entities, entityIds, schedule.StructuralChangesAt, built.StartingEntityCommands, access.Checks);
        HashInterval = built.HashInterval;
        HashTrail = new HashTrail(stores, built.HashTickCapacity);
    }

    /// <summary>The world's random root: every draw its systems take is keyed by it.</summary>
    public WorldSeed Seed { get; }

    /// <summary>The entity IDs of this world, which no other world shares.</summary>
    public EntityIdAllocator Entities { get; }

    /// <summary>The archetype tables this world's entities live in, which no other world shares.</summary>
    internal EntityTables EntityTables { get; }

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
    /// The ID of the module that brought the system a tick runs <paramref name="order"/>th, or that added
    /// the part whose step it is: what a report attributes that system's time to, so a run says which
    /// module, engine or mod, spent the tick.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="SystemCount"/>.
    /// </exception>
    public NamespacedId GetModule(int order) => _schedule.RegistrationAt(InRunOrder(order)).Module;

    /// <summary>The store a module registered under <paramref name="id"/>.</summary>
    /// <exception cref="ArgumentException">No module registered a store under <paramref name="id"/>.</exception>
    public IStateStore GetStore(NamespacedId id) =>
        _stores.Find(id) ?? throw new ArgumentException($"The world has no store '{id}'.", nameof(id));

    /// <summary>
    /// How many stores the world holds: every table and component its modules registered, and its own store
    /// of entity IDs. Whatever lists a world's state walks them by <see cref="GetStore(int)"/>.
    /// </summary>
    public int StoreCount => _stores.All.Length;

    /// <summary>
    /// The store at <paramref name="order"/>, which is ordinal ID order whatever order the modules
    /// registered them in, so the same number names the same store in every run and on every machine.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="StoreCount"/>.
    /// </exception>
    public IStateStore GetStore(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, StoreCount);
        return _stores.All[order];
    }

    /// <summary>
    /// Whether the world fails a system that touches a store it did not declare: what its host built it
    /// with (<see cref="WorldBuilder.ChecksStoreAccess"/>).
    /// </summary>
    public bool ChecksStoreAccess => _access.Checks;

    /// <summary>
    /// How many ticks apart the world's hash ticks are: a tick whose number is a multiple of this is one,
    /// tick 0 first. What its host built it with (<see cref="WorldBuilder.HashInterval"/>).
    /// </summary>
    public int HashInterval { get; }

    /// <summary>Every store's hash at each of the world's latest hash ticks.</summary>
    public HashTrail HashTrail { get; }

    /// <summary>
    /// The world's state as one number: the hashes its stores had when its latest hash tick closed, combined
    /// in the <see cref="HashTrail"/>'s order. Two worlds that give the same number held the same store hashes
    /// at that tick; when they give different ones, the trail says at which tick and in which store they
    /// first differ.
    /// </summary>
    /// <exception cref="InvalidOperationException">The world has closed no hash tick yet.</exception>
    public ulong FinalStateHash() => HashTrail.HashOfTheLatestTick();

    /// <summary>
    /// The world's state as one number as it stands now: every store's hash combined in the
    /// <see cref="HashTrail"/>'s order, which is the number <see cref="FinalStateHash"/> gives when the
    /// latest hash tick is the tick that just closed. A host that has to name the state of a tick its
    /// <see cref="HashInterval"/> does not hash - the last tick of a run, or a tick a scenario asserts on -
    /// takes it with this. The trail is left exactly as it was, and nothing is allocated.
    /// </summary>
    public ulong StateHashNow() => HashTrail.HashOfTheStoresNow();

    /// <summary>
    /// How many elements a chunk of a system's parallel work holds: what its host built it with
    /// (<see cref="WorldBuilder.ChunkSize"/>).
    /// </summary>
    public int ChunkSize { get; }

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
    /// each started on the thread that called this; a system may split its own work across the threads of
    /// the scheduler its context hands it. Every line a system writes carries this tick and that system's ID.
    /// The spawns and removals the systems recorded are applied where
    /// <see cref="SystemPhase.ApplyStructuralChanges"/> begins, in the same order whatever the number of
    /// threads. The tick ends by recording every store's hash in the <see cref="HashTrail"/> when it is a
    /// hash tick, and by closing the tick on the world's metrics, so what any phase recorded is in that tick's
    /// sample (design section 4.4).
    /// </summary>
    public void Advance()
    {
        var tick = Tick;
        var changesAt = _schedule.StructuralChangesAt;
        RunSystems(0, changesAt, tick);

        // Where the engine's own phase begins (work/m1-entities/progress.md, T4): after the last system of
        // the phases before it and before any step a part added to it, so the steps and the Publish systems
        // run on the world the tick's spawns and removals made.
        _commands.Apply();
        RunSystems(changesAt, _schedule.Count, tick);

        // A line written between two ticks belongs to no system and to no entity, so the tick takes both
        // back off the log.
        Log.System = "";
        Log.Entity = default;

        // The close of the tick is where Publish takes the hashes (design section 4.4): after the last
        // system, so a hash is of everything the tick did. The hash tick is worked out from the tick's
        // number, so the world holds no countdown a save would have to keep.
        if (tick % HashInterval == 0)
        {
            HashTrail.Record(tick);
        }

        Metrics.EndTick(tick);
        _nextTimedTick = _nextTimedTick + 1 == TimedTickCapacity ? 0 : _nextTimedTick + 1;
        Tick = tick + 1;
    }

    // The systems a tick runs from one order up to another, one after another, each timed.
    private void RunSystems(int from, int until, long tick)
    {
        var slot = _nextTimedTick * _schedule.Count;

        // One reading before the first system and one after each: a system's time is the span between the two
        // readings around it, so a run reads the clock once per system instead of twice. The reading is
        // taken afresh for each run, so what the world does between two runs is in no system's time.
        var boundary = _time.GetTimestamp();
        for (var order = from; order < until; order++)
        {
            var name = _schedule.NameAt(order);
            Log.Tick = tick;
            Log.System = name;

            // A line of this system is about no entity until the system says so: whatever the system before
            // it logged about is not this one's (work/m1-entities/progress.md, T8).
            Log.Entity = default;
            var context = ContextAt(order);
            _access.Grant(order);
            try
            {
                using (Profiler.OpenZone(name))
                {
                    _schedule.SystemAt(order).Run(in context);
                }
            }
            finally
            {
                // Also when the system threw: a host that looks at the stores of a world whose tick failed
                // is nobody's system, and may read them.
                _access.Revoke(order);
            }

            var closed = _time.GetTimestamp();
            _times[slot + order] = closed - boundary;
            boundary = closed;
        }
    }

    /// <summary>What the system a tick runs <paramref name="order"/>th is told when the next tick runs it.</summary>
    internal SystemContext ContextAt(int order) =>
        new(Tick, Seed, _schedule.IdAt(order), order, _jobs, ChunkSize, _commands, Log);

    private int InRunOrder(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, _schedule.Count);
        return order;
    }
}
