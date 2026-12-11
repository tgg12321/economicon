// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Sim;

/// <summary>
/// One simulated world: the unit of simulation (design section 4.1). Built by <see cref="WorldBuilder"/> from
/// modules, and owning everything its ticks touch, so many worlds run in one process sharing nothing mutable.
/// </summary>
public sealed partial class World
{
    private const int NoSystem = -1;

    /// <summary>How many sim events the tick published, over every one of the world's event types.</summary>
    private const string PublishedEventSeries = "engine:events.published";

    private const string EnginePack = "engine";

    private readonly Schedule _schedule;
    private readonly Invariants _invariants;
    private readonly WorldStores _stores;
    private readonly SystemStoreAccess _access;
    private readonly CommandQueue _commandQueue;
    private readonly WorldEvents _events;
    private readonly WorldTunables _tunables;
    private readonly Counter<long> _eventsPublished;
    private readonly TimeProvider _time;
    private readonly JobScheduler _jobs;
    private readonly EntityCommands _entityCommands;

    // Where a typed submit writes its payload before the queue copies it in. One writer for the world, kept
    // between submits: its buffer grows once to what a payload needs and a submit then allocates nothing.
    private readonly ByteWriter _payload;

    // A ring of the latest ticks' per-system times, tick-major so a tick fills one run of it in run order.
    // Taken once: a tick writes into it and never grows it, which is what the world's 0 bytes a tick needs.
    private readonly long[] _times;
    private int _nextTimedTick;

    // The run order of the system a tick is running right now.
    private int _running = NoSystem;

    internal World(
        Schedule schedule,
        Invariants invariants,
        WorldStores stores,
        SystemStoreAccess access,
        CommandQueue commandQueue,
        WorldEvents events,
        WorldTunables tunables,
        EntityTables entities,
        EntityIdStore entityIds,
        WorldBuilder built)
    {
        _schedule = schedule;
        _invariants = invariants;
        _stores = stores;
        _access = access;
        _commandQueue = commandQueue;
        _payload = new ByteWriter(built.CommandPayloadByteLimit);
        _events = events;
        _tunables = tunables;
        _time = built.Time;
        _jobs = built.Jobs;
        ChunkSize = built.ChunkSize;
        TimedTickCapacity = built.TimedTickCapacity;
        CheckInterval = built.CheckIntervalOfTheWorld;
        _times = new long[schedule.Count * built.TimedTickCapacity];
        Seed = built.Seed;
        Log = built.Log;
        Metrics = built.Metrics;
        Profiler = built.Profiler;
        Entities = entityIds.Ids;
        EntityTables = entities;
        _entityCommands = new EntityCommands(
            entities, entityIds, schedule.StructuralChangesAt, built.StartingEntityCommands, access.Checks);
        HashInterval = built.HashInterval;
        HashTrail = new HashTrail(stores, built.HashTickCapacity);

        // Last of the world's series, after the engine's command step made its own: a module's series keep
        // the places its registration gave them whatever the engine adds.
        _eventsPublished = built.Metrics.CreateMeter(EnginePack).CreateCounter<long>(PublishedEventSeries);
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

    /// <summary>How many tunables the world's modules registered.</summary>
    public int TunableCount => _tunables.Count;

    /// <summary>
    /// The world's <paramref name="index"/>th tunable: what it was registered as and what it is set to now,
    /// in ordinal ID order whatever order the modules registered them in, which is also the order of the
    /// rows of <see cref="Tunables.Store"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="TunableCount"/>.
    /// </exception>
    public TunableSetting GetTunable(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _tunables.Count);
        return _tunables.SettingAt(index);
    }

    /// <summary>
    /// Whether no sim event of any type is waiting to be read. A sim event lives for the tick that published
    /// it, so this is true at every tick boundary and a snapshot of the world keeps no event
    /// (design section 4.7).
    /// </summary>
    public bool EventQueueIsEmpty => _events.NoneQueued;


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
    /// sample (design section 4.4). Every <see cref="CheckInterval"/>th tick is checked against the world's
    /// invariants before that hash and that sample.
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
        try
        {
            RunTick(tick);
        }
        finally
        {
            // Also when a system threw: nothing may publish into a world no tick of which is running, and a
            // host that looks at a world whose tick failed is nobody's system.
            _events.NoPublishing();

            // A tick that threw never reached its own close, so the world's tick number is still the one
            // that was running: that is what says the tick failed. What it published and what its systems
            // recorded are of a tick that did not happen, and are dropped rather than carried over the
            // boundary, so the event queue is empty at every boundary (design section 4.7) and the next
            // Advance runs the tick over on a world whose per-tick state is empty. The commands it applied
            // left the queue in the command step's own finally. What its systems wrote to the stores stays
            // written: nothing short of a snapshot takes a failed tick's writes back.
            if (Tick == tick)
            {
                _events.DropTheFailedTicksEvents();
                _entityCommands.DropTheFailedTicksRecords();
            }
        }
    }

    private void RunTick(long tick)
    {
        var changesAt = _schedule.StructuralChangesAt;
        RunSystems(0, changesAt, tick);

        // Where the engine's own phase begins (work/m1-entities/progress.md, T4): after the last system of
        // the phases before it and before any step a part added to it, so the steps and the Publish systems
        // run on the world the tick's spawns and removals made.
        _entityCommands.Apply();
        RunSystems(changesAt, _schedule.Count, tick);

        // A line written between two ticks belongs to no system and to no entity, so the tick takes both
        // back off the log.
        Log.System = "";
        Log.Entity = default;

        // After the tick's last system and before its hash and metric sample: an invariant sees everything
        // every phase of this tick wrote, the check's own time lands in no system's measured time, and a tick
        // that broke a rule records no hash and publishes no sample, because it has not finished (T1's
        // decision record). A world with checks off pays the one comparison that short-circuits here.
        if (CheckInterval > 0 && tick % CheckInterval == 0)
        {
            _invariants.Check(tick, _access);
        }

        // The close of the tick is where Publish takes the hashes (design section 4.4): after the last
        // system, so a hash is of everything the tick did. The hash tick is worked out from the tick's
        // number, so the world holds no countdown a save would have to keep.
        if (tick % HashInterval == 0)
        {
            HashTrail.Record(tick);
        }

        // Before the tick closes on the metrics, so the tick's events are in its own sample, and after the
        // last system, so no system of the tick reads an empty buffer. Once a tick with the tick's total: a
        // counter's sample is what the ticks it covers added, so nothing is recorded per event.
        _eventsPublished.Add(_events.CloseTick());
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

        // The systems of a tick all run on the thread that called Advance, and that is the only thread a
        // sim event may be published from: a publish compares against this mark.
        _events.PublishingOnThisThread();
        for (var order = from; order < until; order++)
        {
            var name = _schedule.NameAt(order);
            Log.Tick = tick;
            Log.System = name;

            // A line of this system is about no entity until the system says so: whatever the system before
            // it logged about is not this one's (work/m1-entities/progress.md, T8).
            Log.Entity = default;
            RunSystem(order, name, tick);

            var closed = _time.GetTimestamp();
            _times[slot + order] = closed - boundary;
            boundary = closed;
        }
    }

    // One system of the tick, granted its stores while it runs and in a zone of its own.
    private void RunSystem(int order, string name, long tick)
    {
        var context = ContextAt(order);
        _access.Grant(order);
        _running = order;

        // The tick's boundary with a module's own code, where a number it could not hold becomes the engine's
        // own rule broken rather than an engine error. The filter is what keeps a world that checks no rules
        // paying nothing: with checks off the handler never runs, so the overflow leaves Advance as it did
        // before this goal (work/m2-invariants-bundles/progress.md, T1).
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
        finally
        {
            // Also when the system threw: a host that looks at the stores of a world whose tick failed is
            // nobody's system, and may read them.
            _access.Revoke(order);
            _running = NoSystem;
        }
    }

    /// <summary>What the system a tick runs <paramref name="order"/>th is told when the next tick runs it.</summary>
    internal SystemContext ContextAt(int order) =>
        new(Tick, Seed, _schedule.IdAt(order), order, _jobs, ChunkSize, _entityCommands, Log, _access);

    private int InRunOrder(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, _schedule.Count);
        return order;
    }
}
