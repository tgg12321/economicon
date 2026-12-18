// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Session;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// Four <c>core-load</c> worlds of one seed on one shared job scheduler, either advanced one after another or
/// played as the four peers of one lockstep game (<see cref="PeerGroup"/>): the two halves of the suite's
/// multi-peer load, which say what a peered tick costs over the same worlds alone
/// (work/m2-multi-peer-checks/goal.md, *Performance*, the <c>peers-load</c> row). Both halves build their
/// worlds the same way, so what the peered one adds is the sessions, the turns and the checkpoint comparison
/// and nothing besides. The scheduler stays the caller's; everything else here is disposed with the load.
/// </summary>
internal sealed class CoreLoadPeers : IDisposable
{
    /// <summary>The peers one tick of the load plays, which is the worlds either half advances (goal.md).</summary>
    public const int Peers = 4;

    // One player slot per peer, so every peer owns a slot and a turn of the game carries all four
    // (PeerGroup.PeerOwning).
    private const int Slots = Peers;

    // k = 2, the turn delay the goal's row names and the one a peered scenario run plays at
    // (ScenarioPeers.LongestTurnDelay, questions.md A8).
    private const int TurnDelay = ScenarioPeers.LongestTurnDelay;

    // The worlds keep the latest tick's metric samples alone and nothing reads a zone of this load, so each
    // thread's ring holds one and the four worlds share one profiler: with no capture no zone is written, so
    // no ring can mix two worlds' ticks (ScenarioPeers, the same reasons).
    private const int TheLatestTickAlone = 1;

    // The one seed all four worlds are built from, the suite's own (EngineSuite): peers of one game play
    // copies of one world, and the solo half is the same four worlds, so both halves run the same work.
    private const ulong TheSeedOfTheGame = 1;

    private readonly World[] _worlds = new World[Peers];
    private readonly MetricSampler[] _samplers = new MetricSampler[Peers];
    private readonly JsonLinesLog[] _logs = new JsonLinesLog[Peers];
    private readonly IReadOnlyList<IModule>[] _modules = new IReadOnlyList<IModule>[Peers];

    // The four worlds' shape and size, read for the fill ticks and the numbers every peer's world is built
    // to. A module registers the parts of one world, so each peer gets its own of the same shape.
    private readonly CoreLoadModule _shape;

    private readonly bool _peered;
    private PeerGroup? _group;

    /// <summary>
    /// Builds the four worlds, which hold no entity until the load is <see cref="Filled"/> and are in no game
    /// until then either.
    /// </summary>
    /// <param name="shape">The size every peer's world is built to, and the fill ticks it takes to reach it.</param>
    /// <param name="jobs">The pool every world's systems split their chunks across.</param>
    /// <param name="time">The host's clock, the only one the worlds and their profiler read.</param>
    /// <param name="peered">
    /// Whether the four are played as one game's peers, each taking every tick from the turn peer 0 ordered
    /// and comparing its state with peer 0's at every checkpoint. Off, each world is simply advanced, which is
    /// what the peered half is measured against.
    /// </param>
    /// <param name="timedTicks">
    /// How many ticks of its systems' times each world holds: the measured ticks of a pass, so that what the
    /// report takes a median, a 99th percentile and a maximum from is the ticks it judges and no other.
    /// </param>
    public CoreLoadPeers(CoreLoadModule shape, JobScheduler jobs, TimeProvider time, bool peered, int timedTicks)
    {
        _shape = shape;
        _peered = peered;
        var profiler = new Profiler(time, TheLatestTickAlone, jobs.ThreadCount);
        for (var peer = 0; peer < Peers; peer++)
        {
            Build(peer, jobs, time, profiler, timedTicks);
        }
    }

    /// <summary>
    /// The entities the four worlds hold between them, which is what says a pass really ran the load's size
    /// on every peer.
    /// </summary>
    public long LiveEntityCount
    {
        get
        {
            var live = 0L;
            foreach (var world in _worlds)
            {
                live += world.Entities.LiveCount;
            }

            return live;
        }
    }

    /// <summary>
    /// How many checkpoints the peers have compared across all four of them, and none at all where the four
    /// are advanced alone (<see cref="PeerGroup.CheckpointsCompared"/>).
    /// </summary>
    public long CheckpointsCompared => _group?.CheckpointsCompared ?? 0;

    /// <summary>
    /// How many peers' state differed from peer 0's at the first checkpoint one of them did, and none at all
    /// while they agree (<see cref="PeerGroup.Mismatches"/>).
    /// </summary>
    public long MismatchCount => _group?.Mismatches.Count ?? 0;

    /// <summary>
    /// The parallel work one tick of the four worlds does on a pool of <paramref name="threadCount"/> threads:
    /// the chunk size every world is handed and the chunks a tick cuts its work into, which is each world's
    /// ten visit passes over its entities and its two passes over its field store, four times over. A peer's
    /// world splits its work the way a world alone splits it, so both halves put these chunks on the pool.
    /// </summary>
    public static ParallelWork WorkOn(int threadCount)
    {
        var chunksOfAWorld = new CoreLoadModule().ChunksPerTick(CoreLoadModule.ScenarioChunkSize);

        return new ParallelWork(threadCount, CoreLoadModule.ScenarioChunkSize, Peers * chunksOfAWorld);
    }

    /// <summary>
    /// Runs each world's fill ticks, which are the load's setup and no tick of a pass, and puts the four in
    /// one game where the load is peered. The game starts after the fill because a session plays from the
    /// tick its world stands at: the filled world is the game's first tick, and no checkpoint of the setup is
    /// compared.
    /// </summary>
    public CoreLoadPeers Filled()
    {
        for (var fill = 0; fill < _shape.FillTicks; fill++)
        {
            foreach (var world in _worlds)
            {
                world.Advance();
            }
        }

        if (_peered)
        {
            _group = new PeerGroupBuilder(_worlds)
            {
                SlotCount = Slots,
                TurnDelay = TurnDelay,

                // Against one world, because every peer's world registers the same command types from the
                // same modules. core-load registers none, so every turn of this game is an empty one: what
                // the peers cost is the turns and the comparison, never a command's own work.
                CommandTypes = OnePlayerSession.CommandTypesOf(_worlds[PeerGroup.OrderingPeer]),
                Fingerprints = WhatEachPeerLoaded(),
            }.Build();
        }

        return this;
    }

    /// <summary>
    /// Advances all four worlds: as the peers of one game, each on the turn peer 0 ordered for that tick, or
    /// each on its own in seed order where the load is not peered.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// A peer's turn had not arrived although peer 0 had sent it, which no loopback network can meet
    /// (<see cref="PeerGroup.TryAdvance"/>).
    /// </exception>
    public void RunTick()
    {
        if (_group is not { } group)
        {
            foreach (var world in _worlds)
            {
                world.Advance();
            }

            return;
        }

        if (!group.TryAdvance())
        {
            throw new InvalidOperationException(
                "The peers of this load took no tick: the turn peer 0 orders is gathered in the tick it is "
                + "played, so every tick of a loopback game is one the peers can take.");
        }
    }

    /// <summary>
    /// What each system of the four worlds took on every tick they hold, added up over the worlds: one tick
    /// of this load is the four advanced, so what a system cost that tick is what it cost in all of them
    /// (CoreLoadWorlds, the same reading). Read after a pass.
    /// </summary>
    public ScenarioSystemTimes[] SystemTimes() => WorldSystemTimes.Over(_worlds);

    /// <summary>
    /// The four worlds' final state hashes, each under its world's seed and folded into one number, read
    /// after a pass. The peers of one game are copies of one world, so all four stand under the same seed and
    /// the number is the same from both halves of the pair: a turn that carries no command changes no state.
    /// </summary>
    /// <exception cref="InvalidOperationException">A world has closed no hash tick yet.</exception>
    public ScenarioStateHashes StateHashes() => WorldStateHashes.Over(_worlds);

    public void Dispose()
    {
        // A sampler holds its meters and a log its own writing thread until each is disposed; the log goes
        // after the stream it writes, so every line of a pass is in the stream first.
        foreach (var sampler in _samplers)
        {
            sampler.Dispose();
        }

        foreach (var log in _logs)
        {
            log.Dispose();
        }
    }

    // core-load loads no content packs, so what a peer claims at the start is the module its world runs.
    private ContentFingerprint[] WhatEachPeerLoaded()
    {
        var fingerprints = new ContentFingerprint[Peers];
        for (var peer = 0; peer < Peers; peer++)
        {
            fingerprints[peer] = ContentFingerprint.OfNoPacks(_modules[peer]);
        }

        return fingerprints;
    }

    private void Build(int peer, JobScheduler jobs, TimeProvider time, Profiler profiler, int timedTicks)
    {
        var module = new CoreLoadModule(_shape.Entities, _shape.ChurnPerTick, _shape.FieldRows);
        var log = new JsonLinesLog(Stream.Null, world: peer + 1, LogLevel.Information);
        var sampler = new MetricSampler(TheLatestTickAlone);
        _modules[peer] = [module];
        _logs[peer] = log;
        _samplers[peer] = sampler;
        _worlds[peer] = new WorldBuilder(_modules[peer])
        {
            // One seed over all four: peers of one game play copies of one world, and a checkpoint of theirs
            // is comparable only because they do (PeerGroup).
            Seed = new WorldSeed(TheSeedOfTheGame),
            Time = time,
            Log = log,
            Metrics = sampler,
            Profiler = profiler,
            Jobs = jobs,
            ChunkSize = CoreLoadModule.ScenarioChunkSize,
            MaximumLiveEntityIds = module.Entities,
            StartingEntityRows = module.EntitiesPerArchetype,
            StartingEntityCommands = module.ChurnPerTick,

            // The measured ticks of a pass, so the report's numbers for a system are of the ticks it judges
            // (SystemTimes). A checkpoint is compared the tick it is taken and the trail is read once at the
            // end, so one hash tick is all a world keeps.
            TimedTickCapacity = timedTicks,
            HashTickCapacity = 1,

            // Every tick, so the peers compare their state at every tick of a pass: the goal's shape is every
            // store of every peer checked, and both halves pay the same hashing. A pass measures the tick
            // players get, as every world of the suite does (EngineSuite), and with every store hashed every
            // tick the per-store check changes no hash the peers compare.
            CheckpointInterval = 1,
            ChecksStoreAccess = false,
            HashesEveryStoreEveryTick = false,
        }.Build();
    }
}
