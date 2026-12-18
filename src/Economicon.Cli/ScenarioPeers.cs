// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// One scenario played by several peers of one game in one process: every peer builds its own world from the
/// same file, seed and modules, submits the orders of the player slots it owns, and takes each tick from the
/// turn peer 0 ordered (<see cref="PeerGroup"/>, design section 8). It is what shows the peers of a lockstep
/// game do not drift - the same commands applied in the same order, and the same answers to the scenario's
/// claims - which a single-peer run cannot show at all (goal.md, Done when 1).
/// </summary>
/// <remarks>
/// This is the plain form of <see cref="ScenarioRun"/>: no run folder, no report, no replay and no hitch
/// capture, because N worlds would leave N of each and nothing of a peered run is read off a file yet. Its
/// worlds log nowhere, hash at the scenario's checkpoints and keep the latest tick's times alone, so what a
/// run of four peers costs over a run of one is four worlds' ticks and nothing besides.
/// </remarks>
internal sealed partial class ScenarioPeers : IDisposable
{
    /// <summary>
    /// The longest turn delay a scenario's scripted orders can be played at. A scenario writes each order as
    /// the tick it follows, and a command submitted while tick T runs lands on tick T + k, so the peers
    /// submit every order k - 1 ticks before the file names it. At k = 3 the first order would have to be
    /// submitted before the run begins, which no tick of the run can do (questions.md, A8).
    /// </summary>
    public const int LongestTurnDelay = 2;

    /// <summary>
    /// The most peers one scenario run plays as. A group itself takes <see cref="PeerGroup.MostPeers"/>, but
    /// a scenario run builds a whole world per peer in this process, so what it takes is the number one PC
    /// plays and tests at, not the number a session could hold (questions.md, A3).
    /// </summary>
    public const int MostPeers = 8;

    // The worlds keep the latest tick's times and metric samples alone, and nothing reads a zone of a peered
    // run, so each thread's ring holds one (ScenarioRun, the same reasons).
    private const int TheLatestTickAlone = 1;

    // What a system that splits its work is handed for a chunk, as every run of the binary hands it
    // (work/m1-jobs/progress.md, T1).
    private const int ChunkSize = JobsLoad.ScenarioChunkSize;

    private readonly int _turnDelay;
    private readonly JsonLinesLog[] _logs;
    private readonly MetricSampler[] _metrics;
    private readonly World[] _worlds;
    private readonly ScenarioAssertions[] _claims;
    private readonly MemoryStream[]? _recorded;
    private readonly CommandLogWriter[]? _recorders;
    private readonly ScriptedCommands _scripted;
    private readonly PeerGroup _peers;

    // One engine error ends the run, as it ends a single world's (ScenarioRun), so the list holds the one.
    private readonly List<PeerError> _errors = new(1);

    private ScenarioPeers(
        int turnDelay, JsonLinesLog[] logs, MetricSampler[] metrics, World[] worlds,
        ScenarioAssertions[] claims, MemoryStream[]? recorded, CommandLogWriter[]? recorders,
        ScriptedCommands scripted, PeerGroup peers)
    {
        _turnDelay = turnDelay;
        _logs = logs;
        _metrics = metrics;
        _worlds = worlds;
        _claims = claims;
        _recorded = recorded;
        _recorders = recorders;
        _scripted = scripted;
        _peers = peers;
    }

    /// <summary>How many peers play the scenario.</summary>
    public int PeerCount => _worlds.Length;

    /// <summary>How many ticks ahead each peer submits its orders, the same k for every one of them.</summary>
    public int TurnDelay => _turnDelay;

    /// <summary>
    /// How many systems a peer's world runs, which is the same number on every one of them: each builds the
    /// same modules of the same scenario file.
    /// </summary>
    public int SystemCount => _worlds[PeerGroup.OrderingPeer].SystemCount;

    /// <summary>
    /// How many ticks the peers have advanced, which is the same number on every one of them: a tick runs on
    /// all of them or on none (<see cref="PeerGroup.TryAdvance"/>).
    /// </summary>
    public long TicksRun => _worlds[PeerGroup.OrderingPeer].Tick;

    /// <summary>
    /// How many of the scenario's checkpoints the run has compared across every peer
    /// (<see cref="PeerGroup.CheckpointsCompared"/>), at the checkpoint interval the scenario's settings name.
    /// </summary>
    public long CheckpointsCompared => _peers.CheckpointsCompared;

    /// <summary>
    /// The first checkpoint at which a peer's state differed from peer 0's, one entry per peer that differed,
    /// and nothing at all while the peers agree (<see cref="PeerGroup.Mismatches"/>).
    /// </summary>
    public IReadOnlyList<PeerHashMismatch> Mismatches => _peers.Mismatches;

    /// <summary>
    /// The engine error that ended the run, with the peer whose world met it, and nothing at all while no
    /// system of any peer has thrown.
    /// </summary>
    public IReadOnlyList<PeerError> Errors => _errors;

    /// <summary>
    /// Builds <paramref name="peerCount"/> worlds of <paramref name="scenario"/> from
    /// <paramref name="catalog"/>, each with its own modules at the scenario's seed, and puts them in one
    /// peer group at <paramref name="turnDelay"/>. Where <paramref name="recordsCommands"/> is set every
    /// peer records the commands of every turn in memory, which is what one peer's commands are compared
    /// with another's (<see cref="CommandLogOf"/>). Nothing has ticked when it returns.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A turn delay no scripted order could be submitted in time for
    /// (<see cref="LongestTurnDelay"/>), or a peer or slot count no group can be built with
    /// (<see cref="PeerGroupBuilder"/>).
    /// </exception>
    /// <exception cref="WorldLoadException">
    /// The world cannot be built from the modules the scenario named.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A claim of the scenario names state its world does not have, or an order it scripts names a command
    /// type the world has not or carries bytes that are not that type's input.
    /// </exception>
    public static ScenarioPeers Start(
        ScenarioFile scenario, ModuleCatalog catalog, TimeProvider time, JobScheduler jobs, int peerCount,
        int turnDelay, bool recordsCommands)
    {
        RefuseWhatNoPeeredRunCouldPlay(scenario, catalog, time, jobs, peerCount, turnDelay);

        // Before any world: the packs the scenario names, read once and shared by every peer. Many worlds,
        // one database (progress.md, T2), so a peered run reads the content a single-world run of the same
        // file reads instead of playing an empty world. The module set here is built for the def types its
        // modules register and is not a peer's; each peer builds its own below.
        var content = ScenarioContent.LoadedFor(scenario, catalog.Build(scenario), out _);

        var logs = new JsonLinesLog[peerCount];
        var metrics = new MetricSampler[peerCount];
        var worlds = new World[peerCount];
        var modules = new IReadOnlyList<IModule>[peerCount];
        var claims = new ScenarioAssertions[peerCount];
        var recorded = recordsCommands ? new MemoryStream[peerCount] : null;
        var recorders = recordsCommands ? new CommandLogWriter[peerCount] : null;
        try
        {
            // One profiler for all of them: nothing of a peered run is captured, so no zone is ever written
            // and the rings cannot mix two worlds' ticks.
            var profiler = new Profiler(time, TheLatestTickAlone, jobs.ThreadCount);
            for (var peer = 0; peer < peerCount; peer++)
            {
                logs[peer] = new JsonLinesLog(Stream.Null, world: peer + 1, LogLevel.Information);
                metrics[peer] = new MetricSampler(TheLatestTickAlone);
                modules[peer] = catalog.Build(scenario);
                worlds[peer] = TheWorldOf(
                    modules[peer], scenario, content, time, jobs, logs[peer], metrics[peer], profiler);
                claims[peer] = ScenarioAssertions.Over(scenario, worlds[peer]);
                if (recorded is not null && recorders is not null)
                {
                    recorded[peer] = new MemoryStream();
                    recorders[peer] = RecorderOf(worlds[peer], recorded[peer]);
                }
            }

            // Against one world, because every peer's world registers the same command types from the same
            // modules: an order the group submits reaches the peer that owns its slot.
            var scripted = ScriptedCommands.Over(scenario, worlds[PeerGroup.OrderingPeer]);
            var peers = new ScenarioPeers(
                turnDelay, logs, metrics, worlds, claims, recorded, recorders, scripted,
                TheGroupOf(scenario, turnDelay, worlds, modules, recorders));
            peers.SubmitTheOrdersDueAt(peers.TicksRun);
            return peers;
        }
        catch
        {
            CloseThePeersOpened(recorders, recorded, metrics, logs);
            throw;
        }
    }

    /// <summary>
    /// Plays one tick on every peer: peer 0 orders the turn of that tick and sends it to all of them, each
    /// applies it to its own world, and each answers the claims the scenario makes about that tick. The
    /// orders the scenario scripts for the ticks to come go in after it.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// A peer's turn had not arrived although peer 0 had sent it (<see cref="PeerGroup.TryAdvance"/>).
    /// </exception>
    public bool AdvanceTick()
    {
        var tick = TicksRun;
        try
        {
            if (!_peers.TryAdvance())
            {
                return false;
            }
        }
        catch (InvariantFailedException broke)
        {
            RecordBrokenRules(tick, broke);
            return false;
        }
        catch (Exception failure)
        {
            // The load boundary ScenarioRun has around a tick, over a whole group: what a system of the
            // engine or of a mod threw is this run's engine error, named with the peer it happened in and
            // where in that peer, and never a stack trace a shell has to read.
            _errors.Add(TheErrorOf(tick, failure));
            return false;
        }

        for (var peer = 0; peer < _worlds.Length; peer++)
        {
            _claims[peer].Judge(tick, _worlds[peer]);
        }

        SubmitTheOrdersDueAt(TicksRun);
        return true;
    }

    /// <summary>The rules of <paramref name="peer"/>'s world, and so the failures it collected while ticking.</summary>
    public WorldRules RulesOf(int peer)
    {
        RefuseAPeerTheRunHasNot(peer);

        return _worlds[peer].Rules;
    }

    /// <summary>The claims the scenario made of <paramref name="peer"/>'s world, as far as it has answered them.</summary>
    public ScenarioAssertions ClaimsOf(int peer)
    {
        RefuseAPeerTheRunHasNot(peer);

        return _claims[peer];
    }

    /// <summary>
    /// Every command of every turn <paramref name="peer"/> applied, the ones its world refused included, in
    /// the order its world applied them, as the bytes a <see cref="CommandLogReader"/> reads back.
    /// </summary>
    /// <exception cref="InvalidOperationException">The run was not started to record commands.</exception>
    public byte[] CommandLogOf(int peer)
    {
        RefuseAPeerTheRunHasNot(peer);
        if (_recorded is not { } recorded || _recorders is not { } recorders)
        {
            throw new InvalidOperationException(
                "This run records no commands, and a run holds the commands of its turns only when it was "
                + "started to record them.");
        }

        recorders[peer].Flush();
        return recorded[peer].ToArray();
    }

    public void Dispose() => CloseThePeersOpened(_recorders, _recorded, _metrics, _logs);

    // Which peer broke: the group plays the peers in order and a world that threw never left the tick it
    // was running, so the first peer still on that tick is the one whose system threw. Its log is put on
    // its file here, so every line that peer's failed tick wrote is in it (ScenarioRun.AdvanceTick).
    private PeerError TheErrorOf(long tick, Exception failure)
    {
        for (var peer = 0; peer < _worlds.Length; peer++)
        {
            if (_worlds[peer].Tick == tick)
            {
                _logs[peer].Flush();
                return new PeerError(peer, RunError.Of(tick, _worlds[peer], _logs[peer], failure));
            }
        }

        // Every peer got past the tick, so what threw was the group's own work between the ticks rather
        // than a system of any one world.
        return new PeerError(PeerGroup.OrderingPeer, new RunError(tick, "", "", failure.Message));
    }

    // Whatever the run did, nothing it had opened is left open: the worlds hold no handle of their own, the
    // writers go before the streams they write, and the logs' own threads end with them
    // (ScenarioRun.Dispose). A run that failed to build its last peer closes the peers before it this way
    // too.
    private static void CloseThePeersOpened(
        CommandLogWriter[]? recorders, MemoryStream[]? recorded, MetricSampler[] metrics, JsonLinesLog[] logs)
    {
        Close(recorders);
        Close(recorded);
        Close(metrics);
        Close(logs);
    }

    private static void Close<T>(T[]? disposables)
        where T : class, IDisposable
    {
        if (disposables is null)
        {
            return;
        }

        foreach (var disposable in disposables)
        {
            disposable?.Dispose();
        }
    }

    private static void RefuseWhatNoPeeredRunCouldPlay(
        ScenarioFile scenario, ModuleCatalog catalog, TimeProvider time, JobScheduler jobs, int peerCount,
        int turnDelay)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentOutOfRangeException.ThrowIfLessThan(peerCount, PeerGroup.FewestPeers);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(peerCount, MostPeers);
        RefuseATurnDelayNoOrderCouldReach(turnDelay);
    }

    private static void RefuseATurnDelayNoOrderCouldReach(int turnDelay)
    {
        if (turnDelay is < 1 or > LongestTurnDelay)
        {
            throw new ArgumentOutOfRangeException(
                nameof(turnDelay),
                turnDelay,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A scenario writes each order as the tick it follows, and the peers submit it "
                    + $"{turnDelay - 1} ticks before that tick so it lands where the scenario's claims "
                    + $"expect it. A peered run takes a turn delay of 1 to {LongestTurnDelay}."));
        }
    }

    private static World TheWorldOf(
        IReadOnlyList<IModule> modules, ScenarioFile scenario, ScenarioWorldContent content,
        TimeProvider time, JobScheduler jobs, JsonLinesLog log, MetricSampler metrics, Profiler profiler) =>
        new WorldBuilder(modules)
        {
            Seed = scenario.Seed,
            Defs = content.Defs,
            Rules = content.Rules,
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = profiler,
            Jobs = jobs,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = scenario.Settings.MaximumEntities,
            StartingEntityRows = scenario.Settings.MaximumEntities,
            StartingEntityCommands = scenario.Settings.MaximumEntities,
            TimedTickCapacity = TheLatestTickAlone,
            CheckInterval = scenario.Settings.CheckInterval,
            CheckpointInterval = scenario.Settings.CheckpointInterval,
            HashTickCapacity = TheLatestTickAlone,
        }.Build();

    // The log a peer records its turns' commands into, carrying the command types its own world's modules
    // registered, so one peer's records read back as another's do.
    private static CommandLogWriter RecorderOf(World world, MemoryStream into) =>
        new(
            into,
            OnePlayerSession.CommandTypesOf(world),
            PlaySessionBuilder.DefaultCommandPayloadByteLimit,
            CommandLogWriter.DefaultBufferByteCapacity);

    private static PeerGroup TheGroupOf(
        ScenarioFile scenario, int turnDelay, World[] worlds, IReadOnlyList<IModule>[] modules,
        CommandLogWriter[]? recorders) =>
        new PeerGroupBuilder(worlds)
        {
            SlotCount = scenario.Slots,
            TurnDelay = turnDelay,
            CommandTypes = OnePlayerSession.CommandTypesOf(worlds[PeerGroup.OrderingPeer]),
            Modules = modules,
            CommandLogs = recorders,
        }.Build();

    // The orders of the tick the file names, submitted k - 1 ticks early: a command submitted while the
    // worlds stand at tick W lands on tick W + k - 1, which is the tick after the one the file wrote it
    // after, at every turn delay a peered run takes (LongestTurnDelay, questions.md A8).
    private void SubmitTheOrdersDueAt(long tick) =>
        _scripted.SubmitThoseAfter(tick + _turnDelay - LongestTurnDelay, _peers);

    private void RefuseAPeerTheRunHasNot(int peer)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(peer);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(peer, _worlds.Length);
    }
}
