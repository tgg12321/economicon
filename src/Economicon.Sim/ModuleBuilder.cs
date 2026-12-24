// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a module adds its parts through while a world is built. One is handed to each
/// <see cref="IModule.Register"/> call: it knows which module is registering, so every part it takes carries
/// that module's ID into the world's load errors, and it carries the log, metric sampler and profiler of the
/// world being built, so a module makes its systems and their instruments for that one world.
/// </summary>
public sealed partial class ModuleBuilder
{
    private readonly List<SystemRegistration> _systems;
    private readonly List<PartRegistration> _parts;
    private readonly List<InvariantRegistration> _invariants;
    private readonly List<StoreRegistration> _stores;
    private readonly List<PublicationRegistration> _publications;
    private readonly List<HashIntervalRegistration> _hashIntervals;
    private readonly List<StoreVersionRegistration> _storeVersions;
    private readonly List<StoreMigrationRegistration> _storeMigrations;
    private readonly List<ConsoleCommandRegistration> _consoleCommands;
    private readonly RegisteredCommands _commands;
    private readonly WorldEvents _events;
    private readonly WorldTunables _tunables;
    private readonly EntityTables _entities;

    internal ModuleBuilder(
        NamespacedId module,
        List<SystemRegistration> systems,
        List<PartRegistration> parts,
        List<InvariantRegistration> invariants,
        List<StoreRegistration> stores,
        List<PublicationRegistration> publications,
        List<HashIntervalRegistration> hashIntervals,
        List<StoreVersionRegistration> storeVersions,
        List<StoreMigrationRegistration> storeMigrations,
        List<ConsoleCommandRegistration> consoleCommands,
        RegisteredCommands commands,
        WorldEvents events,
        WorldTunables tunables,
        EntityTables entities,
        DefDatabase defs,
        WorldRules rules,
        JsonLinesLog log,
        MetricSampler metrics,
        Profiler profiler)
    {
        Module = module;
        _systems = systems;
        _parts = parts;
        _invariants = invariants;
        _stores = stores;
        _publications = publications;
        _hashIntervals = hashIntervals;
        _storeVersions = storeVersions;
        _storeMigrations = storeMigrations;
        _consoleCommands = consoleCommands;
        _commands = commands;
        _events = events;
        _tunables = tunables;
        _entities = entities;
        Defs = defs;
        Rules = rules;
        Log = log;
        Metrics = metrics;
        Profiler = profiler;
    }

    /// <summary>The ID of the module whose <see cref="IModule.Register"/> is running.</summary>
    public NamespacedId Module { get; }

    /// <summary>
    /// The defs of the world being built: the one database the host loaded, which a module keeps and hands
    /// to the systems it registers, so a system reads content without the world carrying a copy or a
    /// per-tick lookup. The same database is handed to every module of every world built on it, and nobody
    /// changes it, so a system may hold a slot it resolved here for as long as the world lives.
    /// </summary>
    public DefDatabase Defs { get; }

    /// <summary>
    /// The rules of the world being built: the compiled rules of the load, which a module asks for the rule
    /// on a def's field and hands to the system that evaluates it, and the binding of every rule value to
    /// the state those rules are evaluated over (<see cref="BindRuleValue"/>).
    /// </summary>
    public WorldRules Rules { get; }

    /// <summary>
    /// Says that the rule value called <paramref name="name"/> holds, row by row, what
    /// <paramref name="column"/> of <paramref name="store"/> holds: from here a rule that names the value
    /// reads those rows themselves, with nothing copied. One value is bound once, by the module that
    /// registered it (<see cref="IModule.RegisterRuleValues"/>), to a column of the type the value was
    /// registered with: a fixed-point value to a <see cref="Fixed64"/> column and a whole-number value to a
    /// <see cref="long"/> one.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// No module registered the name, the column holds another type, the value is true or false (no column
    /// holds that), or the value is bound already. Thrown out of <see cref="IModule.Register"/>, it fails the
    /// load naming the module.
    /// </exception>
    public void BindRuleValue(string name, TableStore store, int column)
    {
        ArgumentNullException.ThrowIfNull(store);
        Rules.Bind(Module, name, store, column);
    }

    /// <summary>
    /// The log of the world being built, so a module gives its systems loggers of that world and nothing is
    /// shared between two worlds built from the same modules.
    /// </summary>
    public JsonLinesLog Log { get; }

    /// <summary>The metric sampler of the world being built, for the instruments a module's systems record on.</summary>
    public MetricSampler Metrics { get; }

    /// <summary>The profiler of the world being built, for the zones a module's systems open.</summary>
    public Profiler Profiler { get; }

    /// <summary>
    /// Adds one of the module's systems to the world being built. Where it comes in the tick is worked out
    /// once every module has registered, from its phase and its before/after constraints.
    /// </summary>
    public void AddSystem(SystemDeclaration system)
    {
        ArgumentNullException.ThrowIfNull(system);
        _systems.Add(new SystemRegistration(system, Module));
    }

    /// <summary>
    /// Makes a table store for the world being built and registers it under <paramref name="id"/>: the world
    /// owns it and gives it by that ID (<see cref="World.GetStore(Economicon.Core.NamespacedId)"/>), and the module hands the store it gets
    /// back to the systems it registers. The builder makes the store, not the module, so every world gets a
    /// store of its own however often the same module object registers. Two stores under one ID fail the
    /// world's load once every module has registered, naming both modules.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A column type is not one a table holds, or <paramref name="rowCount"/> is negative (see
    /// <see cref="TableStore"/>). Thrown out of <see cref="IModule.Register"/>, it fails the load naming the
    /// module.
    /// </exception>
    public TableStore AddTableStore(NamespacedId id, int rowCount, params ReadOnlySpan<Type> columnTypes)
    {
        var store = new TableStore(id, rowCount, columnTypes);
        _stores.Add(new StoreRegistration(store, Module));
        return store;
    }

    /// <summary>
    /// The same registration, with <paramref name="shape"/> saying the store's rows are a grid, so a column
    /// of it can be drawn as a picture. The shape is registration data: it changes no byte of the store's
    /// form and no hash.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="shape"/> has a width or a height under 1, or <paramref name="rowCount"/> is negative.
    /// Thrown out of <see cref="IModule.Register"/>, it fails the load naming the module.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="shape"/> has cells that are not exactly <paramref name="rowCount"/>, or a column type
    /// is not one a table holds (see <see cref="TableStore"/>). Thrown out of
    /// <see cref="IModule.Register"/>, it fails the load naming the module.
    /// </exception>
    public TableStore AddTableStore(
        NamespacedId id, int rowCount, GridShape shape, params ReadOnlySpan<Type> columnTypes)
    {
        var store = new TableStore(id, rowCount, shape, columnTypes);
        _stores.Add(new StoreRegistration(store, Module));
        return store;
    }

    /// <summary>
    /// Asks for <paramref name="store"/> to be hashed every <paramref name="ticks"/> ticks between the
    /// world's checkpoints, instead of at the interval its host gave every store
    /// (<see cref="WorldBuilder.StoreHashInterval"/>). For a store whose rows are many and whose writes are
    /// rare: a write to it is in the hash its next hash tick takes, and the checkpoints hold every store
    /// whatever its interval, so the number two runs are compared by is the same either way. A run that
    /// hashes every store at every tick
    /// (<see cref="WorldBuilder.HashesEveryStoreEveryTick"/>) hashes this one at every tick too.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// <paramref name="ticks"/> is under 1, two intervals were asked for one store, or the store is not one
    /// the world's modules registered. Refused once every module has registered, naming the store and this
    /// module.
    /// </exception>
    public void HashEvery(IStateStore store, int ticks)
    {
        ArgumentNullException.ThrowIfNull(store);
        _hashIntervals.Add(new HashIntervalRegistration(store.Id, ticks, Module));
    }

    /// <summary>
    /// Says that <paramref name="store"/> holds its values at <paramref name="version"/>, the version a save
    /// records beside the store's bytes (design section 6). A store no module versions is at version 1. Raise
    /// it whenever the store's columns or what its values mean change, and register the step that brings the
    /// version before it up (<see cref="MigrateStore"/>), so a save written by an older build keeps loading.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// <paramref name="version"/> is under 1, two versions were given for one store, or the store is not one
    /// the world's modules registered. Refused once every module has registered, naming the store and this
    /// module.
    /// </exception>
    public void VersionStore(IStateStore store, int version)
    {
        ArgumentNullException.ThrowIfNull(store);
        _storeVersions.Add(new StoreVersionRegistration(store.Id, version, Module));
    }

    /// <summary>
    /// Registers the step that brings <paramref name="store"/> up from <paramref name="fromVersion"/> to the
    /// version after it. Loading a save that holds the store at an older version runs every step from the
    /// version it was saved at up to the one <see cref="VersionStore"/> gave, in order, each handed what the
    /// one before it gave back. A save of a store this build has no whole chain for is refused naming the
    /// store and both versions, so no world is loaded half way.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// <paramref name="fromVersion"/> is under 1 or is not a version the store is past, two steps were
    /// registered from one version of one store, or the store is not one the world's modules registered.
    /// Refused once every module has registered, naming the store and this module.
    /// </exception>
    public void MigrateStore(TableStore store, int fromVersion, StoreMigration migration)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(migration);
        _storeMigrations.Add(new StoreMigrationRegistration(store.Id, fromVersion, migration, Module));
    }

    /// <summary>
    /// Registers a publication of the world being built: the store columns the sim copies into a reader's
    /// own rows at every tick boundary, for whatever view subscribes to the publication's ID
    /// (design section 4.2). The same call for engine and mod code. The world copies it only while a view is
    /// subscribed (<see cref="World.Subscribe"/>), and the copy reads the stores the declaration names and
    /// writes nothing. Two publications under one ID fail the world's load once every module has registered,
    /// naming the ID and both modules.
    /// </summary>
    public void AddPublication(PublicationDeclaration publication)
    {
        ArgumentNullException.ThrowIfNull(publication);
        _publications.Add(new PublicationRegistration(publication, Module));
    }

    /// <summary>
    /// Makes an entity component for the world being built and registers it under <paramref name="id"/>: one
    /// kind of data the world's entities carry, whose values the module's systems reach through the
    /// component it gets back. A component is a store of the world, so its ID is one no other store of the
    /// world has: two under one ID fail the world's load once every module has registered, naming both
    /// modules.
    /// </summary>
    /// <typeparam name="T">
    /// What one entity's value is: a whole number, a <see cref="Fixed64"/>, an <see cref="EntityId"/>, or a
    /// struct of those in declared order with no gap between its fields.
    /// </typeparam>
    /// <exception cref="ArgumentException">
    /// <typeparamref name="T"/> is not a type a component holds. Thrown out of <see cref="IModule.Register"/>,
    /// it fails the load naming the module.
    /// </exception>
    public Component<T> AddComponent<[DynamicallyAccessedMembers(ComponentLayout.Fields)] T>(NamespacedId id)
        where T : unmanaged
    {
        var refused = ComponentLayout.WhyNotHeld(typeof(T), Unsafe.SizeOf<T>(), out var fields);
        if (refused is not null)
        {
            throw new ArgumentException($"Component '{id}' cannot hold {typeof(T)}: {refused}.", nameof(id));
        }

        var component = new Component<T>(id, Module, _entities, fields);
        _entities.Add(component);
        return component;
    }

    /// <summary>
    /// Registers an archetype for the world being built: the set of exactly <paramref name="components"/>,
    /// in any order. Every entity spawned with the archetype it gets back has those components and no others,
    /// and all of them live in one table. Registering a set another module registered gives that same table.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// No component is named, a component is named twice, or one was registered for another world than the
    /// one being built. An archetype needs a component because a component is where a row lives: an entity
    /// of an archetype with none would have a row in no store, so no snapshot of the world could hold it.
    /// Thrown out of <see cref="IModule.Register"/>, it fails the load naming the module.
    /// </exception>
    public Archetype AddArchetype(params ReadOnlySpan<Component> components) => _entities.AddArchetype(components);

    /// <summary>
    /// Registers a query for the world being built: the entities that have every one of
    /// <paramref name="components"/>, whatever else they have, in whichever archetypes any module registers.
    /// The module hands the query it gets back to its systems, which visit those entities through it. A
    /// query of no components visits every entity.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A component was registered for another world than the one being built. Thrown out of
    /// <see cref="IModule.Register"/>, it fails the load naming the module.
    /// </exception>
    public EntityQuery AddQuery(params ReadOnlySpan<Component> components) => _entities.AddQuery(components);

    /// <summary>
    /// Adds a part of the module's own: a kind of part of the world that is not a system. Every part is built
    /// once every module has registered, in the order the parts were added, and before the schedule is worked
    /// out.
    /// </summary>
    public void AddPart(IWorldPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        _parts.Add(new PartRegistration(part, Module));
    }

    /// <summary>
    /// Adds one of the module's invariants to the world being built: a rule the world must always keep,
    /// which the world checks every N ticks once it is given a check interval. Where it comes in check order
    /// is worked out once every module has registered, from its ID.
    /// </summary>
    public void AddInvariant(InvariantDeclaration invariant)
    {
        ArgumentNullException.ThrowIfNull(invariant);
        _invariants.Add(new InvariantRegistration(invariant, Module));
    }

    /// <summary>
    /// Adds one of the module's actions to the world being built, and hands back the action as that world
    /// holds it: what the module names to the command types that run it.
    /// </summary>
    public WorldAction<TInput> AddAction<TInput>(ActionDeclaration<TInput> action)
        where TInput : unmanaged
    {
        ArgumentNullException.ThrowIfNull(action);
        var index = _commands.Actions.Count;
        _commands.Actions.Add(
            new CommandRegistration(action.Id, Module) { Reads = action.Reads, Writes = action.Writes });
        return new WorldAction<TInput>(action.Id, index, action.Action);
    }

    /// <summary>
    /// Registers one of the module's tunables under <paramref name="id"/>: a number a game or a mod sets
    /// while the world runs, within the range the module names here (design section 9). Its value lives in
    /// the world's own <see cref="Tunables.Store"/>, so it is hashed in the trail and a replay reaches the
    /// same state, and it changes only through a <see cref="Tunables.CommandType"/> command. The module
    /// gives what it gets back to the systems that read the value, which name that store among the stores
    /// they read.
    /// </summary>
    /// <typeparam name="T">
    /// <see cref="long"/> for a count or a limit, <see cref="Fixed64"/> for a price, a rate or a ratio.
    /// </typeparam>
    /// <param name="id">The tunable's stable identity, <c>pack:name</c>.</param>
    /// <param name="minimum">The lowest value a set may give it.</param>
    /// <param name="maximum">The highest value a set may give it.</param>
    /// <param name="default">What it is set to until a command sets it. Packs bring defaults in M3.</param>
    /// <exception cref="ArgumentException">
    /// <typeparamref name="T"/> is not a type a tunable holds, or <paramref name="default"/> is outside
    /// <paramref name="minimum"/> to <paramref name="maximum"/>. Thrown out of
    /// <see cref="IModule.Register"/>, it fails the load naming the module.
    /// </exception>
    public Tunable<T> AddTunable<T>(NamespacedId id, T minimum, T maximum, T @default)
        where T : unmanaged =>
        _tunables.Add(id, Module, minimum, maximum, @default);

    /// <summary>
    /// Registers one of the module's console commands under <paramref name="id"/>: something a developer
    /// types into the in-game console, and a control client asks for by the same name, with the same
    /// arguments. This declares it - what it is called, what it does and what it takes - which is what the
    /// one list a console shows and a client is given holds (work/m5-devtools-console/goal.md,
    /// <i>One registry</i>).
    /// </summary>
    /// <param name="id">The command's stable identity, <c>pack:name</c>, which is the name it is run by.</param>
    /// <param name="means">What running it does, in one line, and what it answers.</param>
    /// <param name="takes">The arguments a run of it must carry, in the order they are printed in.</param>
    /// <exception cref="WorldLoadException">
    /// Another module of the world registered the same name, which fails the load once every module has
    /// registered, naming both.
    /// </exception>
    public void AddConsoleCommand(NamespacedId id, string means, params ReadOnlySpan<ConsoleArgument> takes)
    {
        ArgumentException.ThrowIfNullOrEmpty(means);
        _consoleCommands.Add(
            new ConsoleCommandRegistration(new ConsoleEntry(id.ToString(), takes.ToArray(), means), Module));
    }

    /// <summary>
    /// Adds a command type: a command of type <paramref name="id"/> runs <paramref name="action"/> on the
    /// input <paramref name="read"/> finds in its payload, in the tick the command targets. A payload that
    /// does not read is rejected for the engine's own reason
    /// (<see cref="CommandRejections.UnreadablePayload"/>) and changes nothing.
    /// </summary>
    /// <param name="id">The command type's stable identity, <c>pack:name</c>.</param>
    /// <param name="action">The action a command of the type runs.</param>
    /// <param name="read">
    /// The input's generated <c>Read</c> (<see cref="ByteFormatAttribute"/>), which the engine calls on the
    /// command's payload bytes.
    /// </param>
    /// <param name="target">
    /// Where the entity a command of the type acts on is in the input, for a type whose payload names one:
    /// the engine rejects a command whose entity is not alive
    /// (<see cref="CommandRejections.NoSuchEntity"/>) before the action sees it, so no pack writes that
    /// check itself. None for a type that acts on no entity.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The content references of <typeparamref name="TInput"/> cannot be found in a payload of it, so a save
    /// could not put them on this run's numbering: its fields hold a struct of their own, or a field with no
    /// fixed size in the byte format comes before a <see cref="ContentRef"/>.
    /// </exception>
    public void AddCommandType<[DynamicallyAccessedMembers(CommandPayloadLayout.Fields)] TInput>(
        NamespacedId id,
        WorldAction<TInput> action,
        CommandPayloadReader<TInput> read,
        CommandEntityTarget<TInput>? target = null)
        where TInput : unmanaged
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(read);
        _commands.Types.Add(new CommandType<TInput>(id, Module, action, read, target, _commands));
    }
}
