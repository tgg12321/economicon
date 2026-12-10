// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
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
public sealed class WorldBuilder
{
    // Enough to look back over any comparison this engine makes of two short runs, at 2 KB a store
    // (work/m1-table-stores-hashing/progress.md, T7).
    private const int DefaultHashTickCapacity = 256;

    // Four ticks of the 1,000 commands a tick the engine is budgeted for, at 16 bytes of payload a command
    // and no command over 1 KB: about 0.4 MB a world (work/m2-commands-events/progress.md, T2).
    private const int DefaultCommandCapacity = 4096;
    private const int DefaultCommandPayloadByteCapacity = 65_536;
    private const int DefaultCommandPayloadByteLimit = 1024;

    // As small as the entity ID allocator starts, so a world with a handful of entities pays for a handful.
    private const int DefaultStartingEntityRows = 16;

    // As small as the tables start: a world that spawns a handful a tick pays for a handful.
    private const int DefaultStartingEntityCommands = 16;

    private readonly IReadOnlyList<IModule> _modules;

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
    /// How many elements a chunk of a system's parallel work holds. It is part of what the world computes:
    /// a chunk's random stream is keyed by the chunk's index, so the same world run with another chunk size
    /// is another run. It never follows from the number of threads.
    /// </summary>
    public required int ChunkSize { get; init; }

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
    /// at 0, which is what a world built without one does. Whoever builds the world passes it in, so a game
    /// or a scenario chooses how often its rules are checked without the engine holding a constant.
    /// </summary>
    public int CheckInterval { get; init; }

    /// <summary>
    /// Whether the world fails a system that reads or writes a store it did not declare
    /// (<see cref="SystemDeclaration.Reads"/>, <see cref="SystemDeclaration.Writes"/>), and any write to a
    /// store made while no system is running. On unless the host says otherwise, so every test and every
    /// development run checks; a host turns it off for the runs players get and the runs a budget is
    /// measured on, where a store access then costs one comparison for it.
    /// </summary>
    public bool ChecksStoreAccess { get; init; } = true;

    /// <summary>
    /// How many ticks apart the world takes its stores' hashes: a tick whose number is a multiple of this is
    /// a hash tick, tick 0 first. Every tick unless the host says otherwise.
    /// </summary>
    public int HashInterval { get; init; } = 1;

    /// <summary>
    /// How many of the latest hash ticks the world's <see cref="World.HashTrail"/> keeps every store's hash
    /// for. The world takes the memory for all of them once, 8 bytes a store a hash tick.
    /// </summary>
    public int HashTickCapacity { get; init; } = DefaultHashTickCapacity;

    /// <summary>
    /// The most commands the world holds queued for ticks it has not run yet; <see cref="World.Submit"/>
    /// refuses one more. The world takes the memory for all of them once.
    /// </summary>
    public int CommandCapacity { get; init; } = DefaultCommandCapacity;

    /// <summary>The most payload bytes the queued commands hold between them, taken once like the rest.</summary>
    public int CommandPayloadByteCapacity { get; init; } = DefaultCommandPayloadByteCapacity;

    /// <summary>The most payload bytes one command may carry.</summary>
    public int CommandPayloadByteLimit { get; init; } = DefaultCommandPayloadByteLimit;

    /// <summary>
    /// The most sim events of one type the world's systems may publish in one tick; publishing one more
    /// fails the tick rather than dropping it. The world takes the memory for all of them once, for every
    /// event type its modules registered.
    /// </summary>
    public int EventCapacity { get; init; } = WorldEvents.DefaultCapacity;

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
    /// ticks of its stores' hashes, or <see cref="HashInterval"/> or <see cref="ChunkSize"/> is under 1, or
    /// <see cref="CheckInterval"/>, <see cref="CommandCapacity"/>,
    /// <see cref="CommandPayloadByteCapacity"/>, <see cref="CommandPayloadByteLimit"/> or
    /// <see cref="EventCapacity"/> is negative, or a module reads an event type no module registered.
    /// Nothing is built: the world does not exist to be half-loaded.
    /// </exception>
    /// <exception cref="PlatformNotSupportedException">The machine is big-endian.</exception>
    public World Build()
    {
        RefuseABigEndianMachine();

        // Before any module runs: what the host itself got wrong is not worth running a mod's code for.
        RefuseSettingsNoWorldCanHave();

        var ordered = ModuleOrder.Of(_modules);
        var systems = new List<SystemRegistration>();
        var parts = new List<PartRegistration>();
        var stores = new List<StoreRegistration>();
        var invariants = new List<InvariantRegistration>();
        var entityIds = new EntityIdStore(new EntityIdAllocator(MaximumLiveEntityIds));

        // Before the modules register: a command type that names an entity asks the allocator whether the
        // entity its payload named is alive, and it is handed that allocator when it is registered.
        var commands = new RegisteredCommands(entityIds.Ids);
        var events = new WorldEvents(EventCapacity);
        var tunables = new WorldTunables();

        // Before any module registers, so a pack reads the engine's rejections by their type ID alone and a
        // module that registers that ID fails the load as any second registration does.
        var rejections = events.AddTheRejectionType(new NamespacedId(CommandStep.EngineModule), CommandCapacity);
        var entities = new EntityTables(StartingEntityRows, MaximumLiveEntityIds);
        RegisterEveryModule(ordered, systems, parts, invariants, stores, commands, events, tunables, entities);
        tunables.AddToTheWorldBeingBuilt(stores, systems, commands);
        var worldStores = WorldStores.Of(stores, entities.Components, entityIds);

        // After the ID check: the tables are ordered by their components' IDs, which only then are known to
        // be one component each.
        entities.Build();
        RefuseAHashTrailTheWorldCannotHold(worldStores.All.Length);

        commands.RefuseAnIdTwoRegistrationsHave();
        events.RefuseATypeNoModuleRegistered();

        // Before the parts, so a part sees the command step among the systems and can order its own against it.
        var queue = new CommandQueue(CommandCapacity, CommandPayloadByteCapacity, CommandPayloadByteLimit);
        systems.Add(CommandStep.For(queue, rejections, commands, systems, Log, Metrics));
        BuildEveryPart(parts, systems);
        var schedule = Schedule.Of(systems);
        RefuseATimeRingTheWorldCannotHold(schedule.Count);

        // Last, so a store is checked only once it is a world's: a module fills its stores while it
        // registers, before any system could have declared anything.
        var access = SystemStoreAccess.Of(schedule, worldStores, commands, ChecksStoreAccess);
        return new World(
            schedule, Invariants.Of(invariants), worldStores, access, queue, events, tunables, entities, entityIds, this);
    }

    // Each module in dependency order, each with a builder of its own that carries its ID into the world's
    // load errors.
    private void RegisterEveryModule(
        IReadOnlyList<IModule> ordered,
        List<SystemRegistration> systems,
        List<PartRegistration> parts,
        List<InvariantRegistration> invariants,
        List<StoreRegistration> stores,
        RegisteredCommands commands,
        WorldEvents events,
        WorldTunables tunables,
        EntityTables entities)
    {
        foreach (var module in ordered)
        {
            var builder = new ModuleBuilder(
                module.Id,
                systems,
                parts,
                invariants,
                stores,
                commands,
                events,
                tunables,
                entities,
                Log,
                Metrics,
                Profiler);
            Register(module, builder);
        }
    }

    // A store's byte form is its values as they are in memory, and that form is little-endian: a world that
    // cannot give those bytes is never built, and the tick pays nothing for the check.
    private static void RefuseABigEndianMachine()
    {
        if (!BitConverter.IsLittleEndian)
        {
            throw new PlatformNotSupportedException(
                "A world cannot be built on a big-endian machine: its stores' byte forms are little-endian.");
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

    private void RefuseSettingsNoWorldCanHave()
    {
        if (TimedTickCapacity < 1)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world must keep at least one tick of its systems' times, not {TimedTickCapacity}."));
        }

        if (ChunkSize < 1)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's chunk size must be 1 element or more, not {ChunkSize}."));
        }

        if (CheckInterval < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's check interval is a number of ticks, 0 for one that never checks, not {CheckInterval}."));
        }

        if (HashInterval < 1)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world must take its stores' hashes every 1 or more ticks, not {HashInterval}."));
        }

        if (StartingEntityRows < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's archetype tables cannot start with {StartingEntityRows} rows."));
        }

        if (StartingEntityCommands < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's entity command buffer cannot start with room for {StartingEntityCommands} spawns."));
        }

        if (HashTickCapacity < 1)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's hash trail must keep at least one hash tick, not {HashTickCapacity}."));
        }

        if (EventCapacity < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's tick cannot publish {EventCapacity} events of one type."));
        }

        RefuseACommandQueueNoWorldCanHave();
    }

    // None is a queue too: a world built to take no commands refuses every one as it would a full queue's.
    private void RefuseACommandQueueNoWorldCanHave()
    {
        if (CommandCapacity < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's command queue cannot hold {CommandCapacity} commands."));
        }

        if (CommandPayloadByteCapacity < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A world's command queue cannot hold {CommandPayloadByteCapacity} payload bytes."));
        }

        if (CommandPayloadByteLimit < 0)
        {
            throw new WorldLoadException(FormattableString.Invariant(
                $"A command's payload cannot be limited to {CommandPayloadByteLimit} bytes."));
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

    // As with the systems' times below: how many stores registered is the modules' doing, so a capacity too
    // large for them is a load error.
    private void RefuseAHashTrailTheWorldCannotHold(int storeCount)
    {
        var hashes = (long)storeCount * HashTickCapacity;
        if (hashes > Array.MaxLength || HashTickCapacity > Array.MaxLength)
        {
            throw new WorldLoadException(string.Create(
                CultureInfo.InvariantCulture,
                $"A world of {storeCount} stores cannot keep {HashTickCapacity} hash ticks of their hashes: "
                + $"one array holds {Array.MaxLength} numbers."));
        }
    }

    // How many systems registered is not something a host can know before the modules have run, so a capacity
    // it chose being too large for them is a load error like the rest, not a bad argument.
    private void RefuseATimeRingTheWorldCannotHold(int systemCount)
    {
        var times = (long)systemCount * TimedTickCapacity;
        if (times > Array.MaxLength)
        {
            throw new WorldLoadException(string.Create(
                CultureInfo.InvariantCulture,
                $"A world of {systemCount} systems cannot keep {TimedTickCapacity} ticks of their times: "
                + $"that is {times} times, over the {Array.MaxLength} one array holds."));
        }
    }
}
