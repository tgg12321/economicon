// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Sim;

/// <summary>
/// Builds a <see cref="World"/> from its modules and the things the host gives that one world: its seed, the
/// clock to time its work by, the log, metric sampler and profiler its systems write into, the job scheduler
/// and chunk size they split their work with, and how many entity IDs it may hold. The modules may be handed in any order: the builder calls each one's
/// <see cref="IModule.Register"/> after the modules it depends on, and breaks a tie by module ID, so the same
/// modules always register in the same order. Anything wrong with them is a <see cref="WorldLoadException"/>
/// and no world is returned.
/// </summary>
public sealed partial class WorldBuilder
{
    // Enough to look back over any comparison this engine makes of two short runs, at 2 KB a store
    // (work/m1-table-stores-hashing/progress.md, T7).
    private const int DefaultHashTickCapacity = 256;
    private const int DefaultWatchedChangeCapacity = 256;
    // Four ticks of the 1,000 commands a tick the engine is budgeted for, at 16 bytes of payload a command
    // and no command over 1 KB: about 0.4 MB a world (work/m2-commands-events/progress.md, T2).
    private const int DefaultCommandCapacity = 4096;
    private const int DefaultCommandPayloadByteCapacity = 65_536;
    private const int DefaultCommandPayloadByteLimit = 1024;
    // As small as the entity ID allocator starts, so a world with a handful of entities pays for a handful.
    private const int DefaultStartingEntityRows = 16;
    // As small as the tables start: a world that spawns a handful a tick pays for a handful.
    private const int DefaultStartingEntityCommands = 16;
    // Every tick of a debug run: a rule broken on the tick that broke it is what a developer or an agent
    // chasing it needs, and the checks are off in the runs a budget is measured on
    // (work/m2-invariants-bundles/progress.md, T5).
    private const int DefaultCheckIntervalOfADebugRun = 1;
    private readonly IReadOnlyList<IModule> _modules;
    // The settings the loaded content gives, found once when the host named its defs and read by the six
    // properties below. None where the host loaded no content, or where its packs hold no such def: the
    // numbers the host named then stand, which is what every world the engine's own scenarios and tests
    // build runs on (work/m3-world-content/progress.md, T4).
    private readonly WorldSettingsDef? _fromContent;
    private readonly DefDatabase _defs = DefDatabase.None();
    private readonly int _chunkSize;
    private readonly int _storeHashInterval = 1;
    private readonly int _commandCapacity = DefaultCommandCapacity;
    private readonly int _commandPayloadByteCapacity = DefaultCommandPayloadByteCapacity;
    private readonly int _commandPayloadByteLimit = DefaultCommandPayloadByteLimit;
    private readonly int _eventCapacity = WorldEvents.DefaultCapacity;
    /// <summary>Declares a world's modules; nothing registers until <see cref="Build"/> is called.</summary>
    public WorldBuilder(IReadOnlyList<IModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        _modules = modules;
    }
    /// <summary>The world's random root: every draw any of its systems takes is keyed by it.</summary>
    public required WorldSeed Seed { get; init; }
    /// <summary>
    /// The clock the world times its work by. The host hands it in, so no simulation assembly reads a clock
    /// itself and a test can hand in one that stands still.
    /// </summary>
    public required TimeProvider Time { get; init; }
    /// <summary>The log the world's lines go to, with the tick and system of each line set by the world.</summary>
    public required JsonLinesLog Log { get; init; }
    /// <summary>The sampler the world's metrics are recorded on and sampled from, one sample a tick.</summary>
    public required MetricSampler Metrics { get; init; }
    /// <summary>The profiler the world's zones are recorded in.</summary>
    public required Profiler Profiler { get; init; }
    /// <summary>
    /// The job scheduler the world's systems split their work across threads with, handed to each in its
    /// <see cref="SystemContext"/>. It stays the host's: many worlds may be handed the same one, and the host
    /// disposes it when the last of them is done.
    /// </summary>
    public required JobScheduler Jobs { get; init; }
    /// <summary>
    /// The defs the world's content came to: loaded once by the host and handed to every module as it
    /// registers (<see cref="ModuleBuilder.Defs"/>), so any number of worlds read the same one and none
    /// copies it. A database of no defs unless the host names one, which is what the engine's own worlds and
    /// a game's tests run on.
    /// </summary>
    public DefDatabase Defs
    {
        get => _defs;
        init
        {
            _defs = value;
            _fromContent = value.TheOnly<WorldSettingsDef>();
            RefuseWorldSettingsNoWorldCanHold();
        }
    }
    /// <summary>
    /// How many elements a chunk of a system's parallel work holds. It is part of what the world computes:
    /// a chunk's random stream is keyed by the chunk's index, so the same world run with another chunk size
    /// is another run. It never follows from the number of threads.
    /// </summary>
    public required int ChunkSize
    {
        get => _fromContent is null ? _chunkSize : (int)_fromContent.ChunkSize;
        init => _chunkSize = value;
    }
    /// <summary>
    /// The most entity IDs the world may hold at once: the bound its <see cref="World.Entities"/> is built
    /// with.
    /// </summary>
    public required int MaximumLiveEntityIds { get; init; }
    /// <summary>
    /// How many rows each archetype table of the world starts with. A table doubles when it fills, up to
    /// <see cref="MaximumLiveEntityIds"/>, so a host that knows its world's size sets this to keep the
    /// growing out of play.
    /// </summary>
    public int StartingEntityRows { get; init; } = DefaultStartingEntityRows;
    /// <summary>
    /// How many spawns, and as many removals, the world's command buffer starts with room for. It doubles
    /// when the systems of one tick record more, so a host that knows its world's churn sets this to keep
    /// the growing out of play.
    /// </summary>
    public int StartingEntityCommands { get; init; } = DefaultStartingEntityCommands;
    /// <summary>
    /// How many of the latest ticks the world keeps every system's time for, read back through
    /// <see cref="World.GetSystemTime"/>. The world takes the memory for all of them once, so a long run
    /// times its systems without ever allocating.
    /// </summary>
    public required int TimedTickCapacity { get; init; }
    /// <summary>
    /// How many ticks apart the world checks its invariants: every tick at 1, every seventh at 7, and never
    /// at 0. Whoever builds the world passes it in, so a game or a scenario chooses how often its rules are
    /// checked without the engine holding a constant. A world built without one checks every tick while it
    /// checks store access and never otherwise: a debug run is a run that checks both
    /// (<see cref="ChecksStoreAccess"/>), and a scenario that wants its rules checked in a measured run
    /// passes an interval in here.
    /// </summary>
    public int? CheckInterval { get; init; }
    /// <summary>
    /// Whether the world fails a system that reads or writes a store it did not declare
    /// (<see cref="SystemDeclaration.Reads"/>, <see cref="SystemDeclaration.Writes"/>), and any write to a
    /// store made while no system is running. On unless the host says otherwise, so every test and every
    /// development run checks; a host turns it off for the runs players get and the runs a budget is
    /// measured on, where a store access then costs one comparison for it.
    /// </summary>
    public bool ChecksStoreAccess { get; init; } = true;
    /// <summary>
    /// How many ticks apart the world records every store's hash in its <see cref="World.HashTrail"/>: a tick
    /// whose number is a multiple of this is a checkpoint, tick 0 first, and every store is hashed there
    /// whatever its own interval. Every tick unless the host says otherwise.
    /// </summary>
    public int CheckpointInterval { get; init; } = 1;
    /// <summary>
    /// How many ticks apart the world hashes a store between its checkpoints, for a store no module gave an
    /// interval of its own (<see cref="ModuleBuilder.HashEvery"/>). A store a tick does not hash contributes
    /// the hash it has, which is the hash of its state because nothing wrote it since (design section 6); what
    /// the interval decides is how much of a tick the stores that rarely change cost.
    /// </summary>
    public int StoreHashInterval
    {
        get => _fromContent is null ? _storeHashInterval : (int)_fromContent.StoreHashInterval;
        init => _storeHashInterval = value;
    }

    /// <summary>
    /// Whether the world hashes every store at every tick, whatever <see cref="StoreHashInterval"/> and
    /// whatever interval a module gave a store. On unless the host says otherwise, so every test and every
    /// development run has every store's hash of every tick to compare two runs by; a host turns it off for
    /// the runs players get and the runs a budget is measured on, where the intervals then decide.
    /// </summary>
    public bool HashesEveryStoreEveryTick { get; init; } = true;

    /// <summary>
    /// How many of the latest changes the world's watches keep (<see cref="World.Watch"/>), after which each
    /// change overwrites the oldest one held. A watch is set in a development run, where the host reads the
    /// changes as they come, so the world keeps a few hundred of them and never grows the ring.
    /// </summary>
    public int WatchedChangeCapacity { get; init; } = DefaultWatchedChangeCapacity;

    /// <summary>
    /// How many of the latest hash ticks the world's <see cref="World.HashTrail"/> keeps every store's hash
    /// for. The world takes the memory for all of them once, 8 bytes a store a hash tick.
    /// </summary>
    public int HashTickCapacity { get; init; } = DefaultHashTickCapacity;

    /// <summary>
    /// The most commands the world holds queued for ticks it has not run yet; <see cref="World.Submit"/>
    /// refuses one more. The world takes the memory for all of them once.
    /// </summary>
    public int CommandCapacity
    {
        get => _fromContent is null ? _commandCapacity : (int)_fromContent.CommandCapacity;
        init => _commandCapacity = value;
    }

    /// <summary>The most payload bytes the queued commands hold between them, taken once like the rest.</summary>
    public int CommandPayloadByteCapacity
    {
        get => _fromContent is null ? _commandPayloadByteCapacity : (int)_fromContent.CommandPayloadByteCapacity;
        init => _commandPayloadByteCapacity = value;
    }

    /// <summary>The most payload bytes one command may carry.</summary>
    public int CommandPayloadByteLimit
    {
        get => _fromContent is null ? _commandPayloadByteLimit : (int)_fromContent.CommandPayloadByteLimit;
        init => _commandPayloadByteLimit = value;
    }

    /// <summary>
    /// The most sim events of one type the world's systems may publish in one tick; publishing one more
    /// fails the tick rather than dropping it. The world takes the memory for all of them once, for every
    /// event type its modules registered.
    /// </summary>
    public int EventCapacity
    {
        get => _fromContent is null ? _eventCapacity : (int)_fromContent.EventCapacity;
        init => _eventCapacity = value;
    }

    /// <summary>
    /// How many ticks apart the world being built really checks its invariants: what its host asked for, or
    /// the debug run's default when it asked for nothing. The one switch a debug run has is
    /// <see cref="ChecksStoreAccess"/>, so the rules are checked exactly where the stores are.
    /// </summary>
    internal int CheckIntervalOfTheWorld =>
        CheckInterval ?? (ChecksStoreAccess ? DefaultCheckIntervalOfADebugRun : 0);

    /// <summary>
    /// Registers every module in dependency order and returns the world they built.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// Two modules, two systems, two stores, two actions, two command types or two event types share an ID, a system declares a store no module registered, a
    /// module depends on one that was not handed in, the
    /// dependencies or a phase's before/after constraints form a cycle, a constraint names a system no module
    /// registered or the phase order contradicts it, a module's system takes the engine's own phase, two
    /// invariants share an ID, or a module threw while it registered, the world cannot keep
    /// <see cref="TimedTickCapacity"/> ticks of its systems' times or <see cref="HashTickCapacity"/> hash
    /// ticks of its stores' hashes, or <see cref="CheckpointInterval"/>, <see cref="StoreHashInterval"/>, an
    /// interval a module asked for a store (<see cref="ModuleBuilder.HashEvery"/>) or <see cref="ChunkSize"/>
    /// is under 1, or <see cref="CheckInterval"/>, <see cref="CommandCapacity"/>,
    /// <see cref="CommandPayloadByteCapacity"/>, <see cref="CommandPayloadByteLimit"/> or
    /// <see cref="EventCapacity"/> is negative, or a module reads an event type no module registered.
    /// Nothing is built: the world does not exist to be half-loaded.
    /// </exception>
    /// <exception cref="PlatformNotSupportedException">The machine is big-endian.</exception>
    public World Build()
    {
        RefuseWhatNoWorldCanBeBuiltFrom();
        var ordered = ModuleOrder.Of(_modules);
        var systems = new List<SystemRegistration>();
        var parts = new List<PartRegistration>();
        var stores = new List<StoreRegistration>();
        var invariants = new List<InvariantRegistration>();
        var publications = new List<PublicationRegistration>();
        var hashIntervals = new List<HashIntervalRegistration>();
        var storeVersions = new List<StoreVersionRegistration>();
        var storeMigrations = new List<StoreMigrationRegistration>();
        var entityIds = new EntityIdStore(new EntityIdAllocator(MaximumLiveEntityIds));
        // Before the modules register: a command type that names an entity asks the allocator whether the
        // entity its payload named is alive, and it is handed that allocator when it is registered.
        var commands = new RegisteredCommands(entityIds.Ids);
        var events = new WorldEvents(EventCapacity);
        var tunables = new WorldTunables(new TunableDefaults(_defs));
        // Before any module registers, so a pack reads the engine's rejections by their type ID alone and a
        // module that registers that ID fails the load as any second registration does.
        var rejections = events.AddTheRejectionType(new NamespacedId(CommandStep.EngineModule), CommandCapacity);
        // Room for one refusal a command, as the event above has, and for the same reason.
        var refused = new RejectedCommands(CommandCapacity);
        var entities = new EntityTables(StartingEntityRows, MaximumLiveEntityIds);
        RegisterEveryModule(
            ordered, systems, parts, invariants, stores, publications, hashIntervals, storeVersions,
            storeMigrations, commands, events, tunables, entities);
        tunables.AddToTheWorldBeingBuilt(stores, systems, commands);
        var worldStores = WorldStores.Of(stores, entities.Components, entityIds);
        var worldPublications = WorldPublications.Of(publications, worldStores, entities);
        RefuseWhatTheModulesGotWrong(worldStores, entities, commands, events);
        var storeHashes = HashIntervalsOf(worldStores, hashIntervals);
        var versions = StoreVersions.Of(worldStores, storeVersions, storeMigrations);
        var queue = new CommandQueue(CommandCapacity, CommandPayloadByteCapacity, CommandPayloadByteLimit);
        var schedule = Scheduled(systems, parts, worldPublications, queue, rejections, refused, commands);
        // The invariants in check order first: the access check resolves what each of them reads. It is made
        // last, so a store is checked only once it is a world's and every module has filled its own, before
        // any system could have declared anything.
        var checks = Invariants.Of(invariants);
        var access = SystemStoreAccess.Of(
            schedule, worldStores, worldPublications, commands, checks, ChecksStoreAccess);
        return new World(
            schedule, checks, worldStores, storeHashes, versions, worldPublications, access, queue, commands,
            refused, events, tunables, entities, entityIds, Remembered(ordered), this);
    }
    // What the world remembers of the modules it was built from, taken while they are in hand: their own
    // properties are never read again, so nothing a module does later changes what the world was built from.
    private static RegisteredModule[] Remembered(IModule[] ordered)
    {
        var modules = new RegisteredModule[ordered.Length];
        for (var order = 0; order < ordered.Length; order++)
        {
            modules[order] = new RegisteredModule(ordered[order].Id, ordered[order].Version);
        }

        return modules;
    }

    // The schedule a world runs: every module's systems and the engine's own steps, ordered once they are
    // all in. The command step goes in before the parts, so a part sees it among the systems and can order
    // its own steps against it.
    private Schedule Scheduled(
        List<SystemRegistration> systems,
        List<PartRegistration> parts,
        WorldPublications publications,
        CommandQueue queue,
        WorldEvent<CommandRejected> rejections,
        RejectedCommands refused,
        RegisteredCommands commands)
    {
        systems.Add(CommandStep.For(queue, rejections, refused, commands, systems, Log, Metrics));
        BuildEveryPart(parts, systems);

        // After the parts, so the copy runs after every system and step of the Publish phase whoever added
        // it; and only for a world that has something to publish, so a world without publications keeps the
        // schedule it had.
        if (publications.All.Length > 0)
        {
            systems.Add(PublishStep.For(publications, systems, Time, Metrics));
        }

        var schedule = Schedule.Of(systems);
        RefuseATimeRingTheWorldCannotHold(schedule.Count);
        return schedule;
    }

    // Each module in dependency order, each with a builder of its own that carries its ID into the world's
    // load errors.
    private void RegisterEveryModule(
        IReadOnlyList<IModule> ordered,
        List<SystemRegistration> systems, List<PartRegistration> parts,
        List<InvariantRegistration> invariants, List<StoreRegistration> stores,
        List<PublicationRegistration> publications, List<HashIntervalRegistration> hashIntervals,
        List<StoreVersionRegistration> storeVersions, List<StoreMigrationRegistration> storeMigrations,
        RegisteredCommands commands,
        WorldEvents events,
        WorldTunables tunables,
        EntityTables entities)
    {
        foreach (var module in ordered)
        {
            var builder = new ModuleBuilder(
                module.Id, systems, parts, invariants, stores, publications, hashIntervals,
                storeVersions, storeMigrations, commands, events, tunables, entities, Defs, Log, Metrics, Profiler);
            Register(module, builder);
        }
    }

    // The load boundary for a mod's code: whatever a module throws, the host is told which module it was (the
    // moddability rule: a bad mod fails loudly at load, naming its pack).
    private static void Register(IModule module, ModuleBuilder builder)
    {
        try
        {
            module.Register(builder);
        }
        catch (Exception cause)
        {
            throw new WorldLoadException($"Module '{module.Id}' failed while it registered: {cause.Message}", cause);
        }
    }

    // Every part after every module, so a part sees every system of the world it is building for, and in the
    // order the parts were added, which the modules' dependency order already fixes.
    private static void BuildEveryPart(List<PartRegistration> parts, List<SystemRegistration> systems)
    {
        foreach (var registration in parts)
        {
            var builder = new WorldPartBuilder(SeenBy(systems), systems, registration.Module);

            // The same load boundary a module's own code gets: whatever a part throws, the host is told which
            // part it was and which module brought it.
            try
            {
                registration.Part.Build(builder);
            }
            catch (Exception cause)
            {
                throw new WorldLoadException(
                    $"Part '{registration.Part.Id}' of module '{registration.Module}' failed while it built: "
                    + cause.Message,
                    cause);
            }
        }
    }

    // A part's own copy, because a part may add steps while it reads them and a span over a growing list is
    // not safe to hold.
    private static RegisteredSystem[] SeenBy(List<SystemRegistration> systems)
    {
        var seen = new RegisteredSystem[systems.Count];
        for (var i = 0; i < systems.Count; i++)
        {
            var declaration = systems[i].Declaration;
            seen[i] = new RegisteredSystem(declaration.Id, declaration.Phase, systems[i].Module);
        }

        return seen;
    }
}
