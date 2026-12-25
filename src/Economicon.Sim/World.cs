// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using System.Reflection;
using Economicon.Content;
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

    // The modules the world was built from, in registration order: a save names them, so a load can tell
    // whether the world it is restored into is the world that was saved.
    private readonly RegisteredModule[] _modules;

    // How many ticks apart each store is hashed between checkpoints, one for each store in the order the
    // world holds them, so a tick reads a store's interval by the place it is at and nothing is looked up.
    private readonly int[] _storeHashIntervals;

    // What version each store holds its values at and the steps that bring an older save's store up to it.
    private readonly StoreVersions _storeVersions;
    private readonly WorldPublications _publications;
    private readonly SystemStoreAccess _access;
    private readonly CommandQueue _commandQueue;
    private readonly RegisteredCommands _registeredCommands;
    private readonly RejectedCommands _rejectedCommands;
    private readonly WorldEvents _events;
    private readonly WorldTunables _tunables;
    private readonly WorldConsoleCommands _consoleCommands;
    private readonly WorldInspectorViews _inspectorViews;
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

    // Set in the constructor, like the other parts the world was built with, and the only thing that reads
    // or replaces the database: Defs, the context of every system, and the engine's reload action go through
    // it.
    private readonly WorldContent _content;

    internal World(
        Schedule schedule, Invariants invariants, WorldStores stores, int[] storeHashIntervals,
        StoreVersions storeVersions, WorldPublications publications, SystemStoreAccess access,
        CommandQueue commandQueue, RegisteredCommands registeredCommands, RejectedCommands rejectedCommands,
        WorldEvents events, WorldTunables tunables, WorldConsoleCommands consoleCommands,
        WorldInspectorViews inspectorViews,
        EntityTables entities, EntityIdStore entityIds,
        WorldRules rules, WorldContent content, RegisteredModule[] modules, WorldBuilder built)
    {
        _modules = modules;
        _schedule = schedule;
        _invariants = invariants;
        _stores = stores;
        _publications = publications;
        _access = access;
        _commandQueue = commandQueue;
        _registeredCommands = registeredCommands;
        _rejectedCommands = rejectedCommands;

        // Room for the longest payload a command of this world may carry, from the start: a host submits on
        // the tick thread, where a buffer that grows into existence is a tick that allocates.
        _payload = new ByteWriter(built.CommandPayloadByteLimit, built.CommandPayloadByteLimit);
        _events = events;
        _tunables = tunables;
        _consoleCommands = consoleCommands;
        _inspectorViews = inspectorViews;
        _time = built.Time;
        _jobs = built.Jobs;
        ChunkSize = built.ChunkSize;
        TimedTickCapacity = built.TimedTickCapacity;
        CheckInterval = built.CheckIntervalOfTheWorld;
        _times = new long[schedule.Count * built.TimedTickCapacity];
        Seed = built.Seed;
        _content = content;
        Rules = rules;
        Log = built.Log;
        Metrics = built.Metrics;
        Profiler = built.Profiler;
        Entities = new WorldEntityIds(this, entityIds);
        EntityTables = entities;
        _entityCommands = new EntityCommands(
            entities, entityIds, schedule.StructuralChangesAt, built.StartingEntityCommands, access.Checks);
        WatchedChangeCapacity = built.WatchedChangeCapacity;
        CheckpointInterval = built.CheckpointInterval;
        StoreHashInterval = built.StoreHashInterval;
        HashesEveryStoreEveryTick = built.HashesEveryStoreEveryTick;
        _storeHashIntervals = storeHashIntervals;
        _storeVersions = storeVersions;
        HashTrail = new HashTrail(stores, built.HashTickCapacity);
        // Last of the world's series, after the engine's command step made its own: a module's series keep
        // the places its registration gave them whatever the engine adds.
        _eventsPublished = built.Metrics.CreateMeter(EnginePack).CreateCounter<long>(PublishedEventSeries);
    }

    /// <summary>The world's random root: every draw its systems take is keyed by it.</summary>
    public WorldSeed Seed { get; }

    /// <summary>
    /// The defs this world is running on: the ones its host loaded, until a reload puts another database in
    /// use (<see cref="StageReload"/>). The same database serves any number of worlds: the world holds a
    /// reference to it and never a copy, and a reload replaces that reference rather than changing anything
    /// the other worlds are reading.
    /// </summary>
    public DefDatabase Defs => _content.Defs;

    /// <summary>How many reloads this world has applied, which no refused reload counts towards.</summary>
    public long Reloads => _content.Reloads;

    /// <summary>
    /// The last reload this world applied: the tick it swapped at and the fingerprint of the content in use
    /// since. None until a reload is applied, whatever the world's host has staged.
    /// </summary>
    public AppliedReload? LastReload => _content.LastReload;

    /// <summary>
    /// Stages a prepared content database for this world and returns the reload to submit as a command: the
    /// swap itself happens when that command applies, at the start of its target tick, so one mutation path
    /// stays. Staging again before the command applies replaces what is staged, and a reload names the
    /// staging it came from, so only the staging a command was taken from can apply it.
    /// </summary>
    /// <param name="defs">The prepared database, which must outlive the command naming it.</param>
    /// <param name="fingerprint">The fingerprint of the content that database was loaded from.</param>
    public ContentReload StageReload(DefDatabase defs, ContentFingerprint fingerprint)
    {
        ArgumentNullException.ThrowIfNull(defs);
        ArgumentNullException.ThrowIfNull(fingerprint);
        return _content.Stage(defs, fingerprint.Value);
    }

    /// <summary>
    /// The compiled rules of the load this world was built from, bound to this world's own stores: a system
    /// finds the rule written on a def's field and evaluates it over a run of the rows those values live in.
    /// </summary>
    public WorldRules Rules { get; }

    /// <summary>The entity IDs of this world, which no other world shares.</summary>
    public WorldEntityIds Entities { get; }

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
    /// run: 0 for a world that has not advanced. The tick that failed stays the next tick of a faulted
    /// world, because nothing closed it (<see cref="Fault"/>).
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

    /// <summary>
    /// The determinism tier the assembly of the system a tick runs <paramref name="order"/>th was built to,
    /// or null for an assembly carrying no tier stamp, which is a test's or a tool's system rather than a
    /// simulation assembly. A host reads it to see what a world is fit for: tier A results hold on one
    /// machine alone, so a lockstep session refuses a world that runs one (design section 5).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="SystemCount"/>.
    /// </exception>
    public SimTier? GetSystemTier(int order) =>
        _schedule.SystemAt(InRunOrder(order)).GetType().Assembly
            .GetCustomAttribute<SimAssemblyAttribute>()?.Tier;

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

    /// <summary>How many console commands the world's modules registered.</summary>
    public int ConsoleCommandCount => _consoleCommands.Count;

    /// <summary>
    /// The world's <paramref name="index"/>th console command, as a console and a control client are told
    /// about it and with the code running it reaches, in ordinal name order whatever order the modules
    /// registered them in.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="ConsoleCommandCount"/>.
    /// </exception>
    public RunnableEntry GetConsoleCommand(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _consoleCommands.Count);
        return _consoleCommands.EntryAt(index);
    }

    /// <summary>How many inspector views the world's modules registered, the engine's own among them.</summary>
    public int InspectorViewCount => _inspectorViews.Count;

    /// <summary>
    /// The world's <paramref name="index"/>th inspector view, with the code that writes its rows, in ordinal
    /// ID order whatever order the modules registered them in.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="InspectorViewCount"/>.
    /// </exception>
    public InspectorView GetInspectorView(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _inspectorViews.Count);
        return _inspectorViews.ViewAt(index);
    }

    /// <summary>Which module registered the world's <paramref name="index"/>th inspector view.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is negative or is not under <see cref="InspectorViewCount"/>.
    /// </exception>
    public NamespacedId ModuleOfInspectorView(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _inspectorViews.Count);
        return _inspectorViews.ModuleAt(index);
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
