// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using System.Globalization;
using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Sim;

/// <summary>
/// One simulated world: the unit of simulation (design section 4.1). Built by <see cref="WorldBuilder"/> from
/// modules, and owning everything its ticks touch, so many worlds run in one process sharing nothing mutable.
/// </summary>
public sealed class World
{
    private const int NoSystem = -1;

    /// <summary>How many sim events the tick published, over every one of the world's event types.</summary>
    private const string PublishedEventSeries = "engine:events.published";

    private const string EnginePack = "engine";

    private readonly Schedule _schedule;
    private readonly WorldStores _stores;
    private readonly SystemStoreAccess _access;
    private readonly CommandQueue _commandQueue;
    private readonly WorldEvents _events;
    private readonly WorldTunables _tunables;
    private readonly Counter<long> _eventsPublished;
    private readonly TimeProvider _time;
    private readonly JobScheduler _jobs;
    private readonly EntityCommands _entityCommands;

    // A ring of the latest ticks' per-system times, tick-major so a tick fills one run of it in run order.
    // Taken once: a tick writes into it and never grows it, which is what the world's 0 bytes a tick needs.
    private readonly long[] _times;
    private int _nextTimedTick;

    // The run order of the system a tick is running right now.
    private int _running = NoSystem;

    internal World(
        Schedule schedule,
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
        _stores = stores;
        _access = access;
        _commandQueue = commandQueue;
        _events = events;
        _tunables = tunables;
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

    /// <summary>The store a module registered under <paramref name="id"/>.</summary>
    /// <exception cref="ArgumentException">No module registered a store under <paramref name="id"/>.</exception>
    public IStateStore GetStore(NamespacedId id) =>
        _stores.Find(id) ?? throw new ArgumentException($"The world has no store '{id}'.", nameof(id));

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

    /// <summary>How many commands are queued for ticks the world has not run yet.</summary>
    public int QueuedCommandCount => _commandQueue.Count;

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
    /// The queued command that applies <paramref name="index"/>th: by target tick, then player slot, then
    /// sequence, whatever order the commands were submitted in. Its payload is over the queue's own bytes,
    /// good until the next <see cref="Submit"/> or <see cref="Advance"/>. A new world built from the same
    /// inputs and handed every queued command goes on as this one does.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="QueuedCommandCount"/>.
    /// </exception>
    public Command GetQueuedCommand(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _commandQueue.Count);
        return _commandQueue[index];
    }

    /// <summary>
    /// Queues a command for the tick it targets: the one way anything outside the world changes it (design
    /// section 4.7). The host calls it between two ticks; a command for <see cref="Tick"/> applies on the next
    /// <see cref="Advance"/>. The world copies the payload. Nothing is checked against the world's state
    /// here: the command's own action validates it in the tick that applies it, so every machine decides the
    /// same way whenever the command arrived.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The command targets a tick that has already run, another command with its target tick, player slot
    /// and sequence is queued, or its payload is over <see cref="WorldBuilder.CommandPayloadByteLimit"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The queue holds <see cref="WorldBuilder.CommandCapacity"/> commands or has no room left in its
    /// <see cref="WorldBuilder.CommandPayloadByteCapacity"/> bytes, or a tick is running: a system changes
    /// the world by calling an action, never by submitting a command.
    /// </exception>
    public void Submit(in Command command)
    {
        if (_running != NoSystem)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"System '{_schedule.IdAt(_running)}' submitted a command of type '{command.Type}' while tick "
                + $"{Tick} runs: commands come from the host between two ticks, and a system calls an action "
                + $"directly."));
        }

        if (command.TargetTick < Tick)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The command of type '{command.Type}' from player slot {command.PlayerSlot} with sequence "
                    + $"{command.Sequence} targets tick {command.TargetTick}, which has already run: the "
                    + $"world's next tick is {Tick}."),
                nameof(command));
        }

        _commandQueue.Submit(in command);
    }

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
        try
        {
            RunTick(tick);
        }
        finally
        {
            // Also when a system threw: nothing may publish into a world no tick of which is running, and a
            // host that looks at a world whose tick failed is nobody's system.
            _events.NoPublishing();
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
            var context = ContextAt(order);
            _access.Grant(order);
            _running = order;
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
                _running = NoSystem;
            }

            var closed = _time.GetTimestamp();
            _times[slot + order] = closed - boundary;
            boundary = closed;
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
