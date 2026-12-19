// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The world a snapshot's state is read back into so a query can be answered on it. A snapshot holds its
/// stores and not the modules that registered them (the module list belongs to a save's metadata, which
/// M6 adds), and a world takes its state back only when its stores are exactly the saved world's. So the
/// modules are found from the stores: one probe world is built from each module of the catalog, and every
/// module whose stores the snapshot holds is part of the world the state goes into. A probe world is built
/// and dropped without running a tick, which costs a module's registration and nothing else.
/// </summary>
internal sealed class SnapshotWorld : IDisposable
{
    /// <summary>
    /// The most entity IDs a world read back from a snapshot may hold at once where the command line asks
    /// for no other bound. A snapshot does not say how many its world held, and the bound is a build input:
    /// this is well above any world the engine's own runs take a snapshot of, and a snapshot of a larger
    /// world is refused by name, saying the bound it was read with.
    /// </summary>
    public const int DefaultMostEntities = 1 << 20;

    // Nothing here runs a system, so the scheduler is never asked to split work: one thread is all a
    // world needs to be built and handed its state back.
    private const int JobThreadsForOneAnswer = 1;

    // A probe world is never ticked and never restored into, so one ID is as many as it needs.
    private const int OneEntity = 1;

    // The chunk size and the timings are a running world's inputs; this world only hands its stores their
    // bytes back and reads one answer out of them, and never runs a tick.
    private const int ChunkSize = JobsLoad.ScenarioChunkSize;
    private const int OneTick = 1;

    private readonly ModuleCatalog _catalog;
    private readonly TimeProvider _time;
    private readonly JobScheduler _jobs = new(JobThreadsForOneAnswer);
    private readonly JsonLinesLog _log;
    private readonly List<MetricSampler> _samplers = [];

    public SnapshotWorld(ModuleCatalog catalog, TimeProvider time)
    {
        _catalog = catalog;
        _time = time;

        // Nothing here runs a tick, so nothing logs; the lines a module writes while registering have
        // nowhere to go that a reader of the answer would want them.
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Warning);

        // No packs named is still a world whose modules bind their rule values, so the rules a world gets by
        // default are none against the catalogue those modules register, not against an empty one.
        Rules = CompiledRules.None(catalog.RuleValues());
    }

    /// <summary>
    /// The content the world a snapshot is read back into was built from. A snapshot holds state and not the
    /// defs its dense IDs stand for, so a query of a def or of the ID table is answered from the packs the
    /// command line names, and a world given none holds no defs.
    /// </summary>
    public DefDatabase Defs { get; init; } = DefDatabase.None();

    /// <summary>
    /// The rules compiled from that content, which the world's systems read their values out of. A query is
    /// answered without running a tick, so none of them is ever worked out here; they are what lets a module
    /// that binds a rule value register at all.
    /// </summary>
    public CompiledRules Rules { get; init; }

    /// <summary>
    /// A world of the modules that registered the stores <paramref name="saved"/> holds, with the saved
    /// state read back into it, or null with <paramref name="whyNot"/> saying which stores no module of the
    /// catalog accounts for.
    /// </summary>
    /// <exception cref="ByteFormatException">
    /// The saved state is not this world's: a store it holds reads back as something else, or its world
    /// held more entity IDs at once than <paramref name="mostEntities"/> allows.
    /// </exception>
    public World? Restoring(SavedWorld saved, int mostEntities, out string? whyNot)
    {
        var into = Building(saved, mostEntities, out whyNot);
        if (into is not null)
        {
            saved.RestoreInto(into);
        }

        return into;
    }

    /// <summary>
    /// A world of the modules that registered the stores <paramref name="saved"/> holds, with none of the
    /// saved state read back into it yet, or null with <paramref name="whyNot"/> saying which stores no
    /// module of the catalog accounts for. This is what a caller that restores the state itself asks for: a
    /// diff restores both states as it walks them (<see cref="SavedWorldStateDiff"/>).
    /// </summary>
    public World? Building(SavedWorld saved, int mostEntities, out string? whyNot)
    {
        var state = (ISavedWorldState)saved;
        var wanted = new List<NamespacedId>();
        var accounted = new bool[state.StoreCount];
        foreach (var id in _catalog.Ids)
        {
            if (TheStoresOf(id, out var registered) && MarkWhatItAccountsFor(state, registered, accounted))
            {
                wanted.Add(id);
            }
        }

        var missing = string.Join(
            ", ",
            Enumerable.Range(0, state.StoreCount)
                .Where(at => !accounted[at])
                .Select(at => state.StoreIdAt(at).ToString()));
        if (missing.Length > 0)
        {
            whyNot =
                $"The snapshot holds stores no module of this program registers: {missing}. "
                + $"This program has: {_catalog.NamesWithVersions}.";
            return null;
        }

        whyNot = null;
        return Build(wanted, saved.Seed, mostEntities, saved.QueuedCommandCount, Rules);
    }

    public void Dispose()
    {
        foreach (var sampler in _samplers)
        {
            sampler.Dispose();
        }

        _log.Dispose();
        _jobs.Dispose();
    }

    // Every store one module and the modules it depends on register, read off a world built from them
    // alone. A module whose own registration fails without the rest of its world accounts for no store:
    // then the stores it would have registered go unaccounted for, and the snapshot is refused by name.
    private bool TheStoresOf(NamespacedId module, out NamespacedId[] registered)
    {
        World probe;
        try
        {
            // A probe discovers stores without the other modules that bind the loaded rules' values.
            // Keep their catalogue so this module can bind its values, but validate no rules here.
            probe = Build([module], new WorldSeed(0), OneEntity, queuedCommands: 0, CompiledRules.None(Rules.Values));
        }
        catch (WorldLoadException)
        {
            registered = [];
            return false;
        }

        registered = new NamespacedId[probe.StoreCount];
        for (var at = 0; at < registered.Length; at++)
        {
            registered[at] = probe.GetStore(at).Id;
        }

        return true;
    }

    // Whether the snapshot holds every store these modules registered, and if so which of its stores they
    // are. A module of some other world is left out: it would register a store the saved world has not, and
    // a world whose stores are not the saved world's cannot take the state back at all.
    private static bool MarkWhatItAccountsFor(
        ISavedWorldState state, NamespacedId[] registered, bool[] accounted)
    {
        var at = new int[registered.Length];
        for (var which = 0; which < registered.Length; which++)
        {
            at[which] = -1;
            for (var held = 0; held < state.StoreCount; held++)
            {
                if (state.StoreIdAt(held) == registered[which])
                {
                    at[which] = held;
                    break;
                }
            }

            if (at[which] < 0)
            {
                return false;
            }
        }

        foreach (var held in at)
        {
            accounted[held] = true;
        }

        return true;
    }

    private World Build(
        IReadOnlyList<NamespacedId> modules, WorldSeed seed, int mostEntities, int queuedCommands,
        CompiledRules rules)
    {
        var sampler = new MetricSampler(OneTick);
        _samplers.Add(sampler);
        return new WorldBuilder(_catalog.MadeWithWhatTheyDependOn(modules))
        {
            Defs = Defs,
            Rules = rules,
            Seed = seed,
            Time = _time,
            Log = _log,
            Metrics = sampler,
            Profiler = new Profiler(_time, capacity: OneTick),
            Jobs = _jobs,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = mostEntities,
            TimedTickCapacity = OneTick,
            HashTickCapacity = OneTick,

            // Room for exactly the commands the snapshot has queued: a world whose queue is smaller refuses
            // the state, and nothing here ever queues another.
            CommandCapacity = Math.Max(queuedCommands, OneTick),
        }.Build();
    }
}
