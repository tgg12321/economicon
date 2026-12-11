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

    // How many of the latest ticks the ring holds times for. Counted rather than worked out from the tick
    // number, because a world restored from a save stands at a tick it never ran (Restore).
    private int _timedTicksHeld;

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
        _payload = new ByteWriter(built.CommandPayloadByteLimit);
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
    /// registered them in, so the same number names the same store in every run and on every machine. It is
    /// also the order of the <see cref="HashTrail"/>'s entries, and the order a snapshot lists the stores
    /// in, so a snapshot needs no closed hash tick to find them.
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
    /// Whether no spawn and no removal is waiting to be applied. The world applies the lot where
    /// <see cref="SystemPhase.ApplyStructuralChanges"/> begins and drops what a failed tick recorded, so this
    /// is true at every tick boundary and a snapshot of the world keeps no record (design section 4.4).
    /// </summary>
    public bool EntityCommandBufferIsEmpty => _entityCommands.NoneRecorded;

    /// <summary>
    /// The ID of the system a tick is running right now, and the ID with no text between two ticks: what a
    /// call that belongs between two ticks names when it refuses.
    /// </summary>
    public NamespacedId RunningSystem => _running == NoSystem ? default : _schedule.IdAt(_running);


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
    /// <see cref="TimedTickCapacity"/>, after which each tick overwrites the oldest one held. A world
    /// restored from a save holds none until it runs a tick of its own: the saved run's times are not state
    /// a snapshot keeps.
    /// </summary>
    public int TimedTickCount => _timedTicksHeld;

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
        var oldest = _timedTicksHeld < TimedTickCapacity ? 0 : _nextTimedTick;
        var slot = (oldest + timedTick) % TimedTickCapacity;
        return _times[(slot * _schedule.Count) + at];
    }

    private int InRunOrder(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, _schedule.Count);
        return order;
    }
}
