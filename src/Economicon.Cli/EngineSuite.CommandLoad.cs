// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The suite's command and event scenario, <c>engine:command-load</c>: the <c>core-load</c> world with a
/// thousand commands submitted and applied every tick, a tenth of them refused, and ten thousand sim events
/// published and read in the same tick (goal.md, *Performance*). It runs straight after <c>core-load</c> in a
/// pass, because what it promises is the difference between the two medians of one run. In a file of its own,
/// as core-load is (EngineSuite.CoreLoad.cs).
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The name of the scenario, which its own report and <c>core-load</c>'s pair are read by.</summary>
    public const string CommandLoadName = $"{Name}:command-load";

    // The report's names for what the measured ticks really did, each a field of its own: a tick that
    // applied, refused, published or read something else than the scenario's shape shows here.
    private const string CommandsAppliedCountName = "commandsApplied";
    private const string CommandsRejectedCountName = "commandsRejected";
    private const string SimEventsPublishedCountName = "simEventsPublished";
    private const string SimEventsReadCountName = "simEventsRead";

    private CommandLoadModule? _commandLoadOrders;
    private MetricSampler? _commandLoadMetrics;
    private JsonLinesLog? _commandLoadLog;
    private World? _commandLoadWorld;
    private WorkerBytes? _commandLoadWorkers;

    // The scenario as the suite hands it over, as core-load's is. Beside that scenario's own fields it
    // carries what its commands and events did and what they left behind, and the millisecond its median may
    // add to core-load's.
    private BenchmarkScenario CommandLoadScenarioOf() =>
        new(CommandLoadName, CoreLoadWarmUpTicks, CoreLoadMeasuredTicks, CommandLoadBudget,
            StartCommandLoad)
        {
            ParallelWork = CoreLoadWork,
            Systems = () => SystemTimesOf(_commandLoadWorld),

            // The tick hands its chunks to the suite's pool, as core-load's does, and the verb holds those
            // threads' bytes to the zero-byte rule with the tick thread's own.
            AllocatedOnOtherThreads = () => _commandLoadWorkers?.Read() ?? 0,
            StateHashes = () => StateHashesOf(_commandLoadWorld),
            Counts = CommandLoadCounts,
            AddedCostLimit = AtMostAMillisecondOverCoreLoad,

            // The state the pass's commands and its events left, the one line a reader can compare between
            // two machines without running a test: a tick that counted its work without doing it, or one
            // whose events were elided, shows here (as hash-load's last hash does).
            Produced = CommandLoadProduced,
        };

    // Out of the scenario above so its list of fields stays short, as core-load's counts are.
    private Dictionary<string, long> CommandLoadCounts() =>
        new(StringComparer.Ordinal)
        {
            [CommandsAppliedCountName] = _commandLoadOrders?.CommandsApplied ?? 0,
            [CommandsRejectedCountName] = _commandLoadOrders?.CommandsRejected ?? 0,
            [SimEventsPublishedCountName] = _commandLoadOrders?.EventsPublished ?? 0,
            [SimEventsReadCountName] = _commandLoadOrders?.EventsRead ?? 0,
        };

    private string CommandLoadProduced() =>
        FormattableString.Invariant(
            $"orders {_commandLoadOrders?.OrderTotal ?? 0}, events {_commandLoadOrders?.EventTotal ?? 0}");

    // A pass of its own for every start, as core-load's is: the world a pass churns is built and filled in
    // its own start, so the first measured tick costs what the last one does.
    private Action<long> StartCommandLoad(TimeProvider time)
    {
        var load = new CoreLoadModule();
        var orders = new CommandLoadModule();
        var metrics = new MetricSampler(RingCapacity);

        // The log's lines go to Stream.Null, as every world scenario's do: a tick pays for writing each of
        // its hundred rejection lines and not for a disk. Its limit is twice what a tick writes, so it
        // writes every line it wrote when its baseline was stored and the limit is still checked on each one.
        var log = new JsonLinesLog(
            Stream.Null, WorldId, LogLevel.Information, CommandLoadModule.LogLinesPerTick);
        var world = ACommandLoadWorld(time, load, orders, metrics, log);
        for (var fill = 0; fill < load.FillTicks; fill++)
        {
            world.Advance();
        }

        // A pass of its own for every start, as core-load has: the sampler holds its meters and the log its
        // thread until they are disposed, so the pass before this one goes now and the last one on dispose.
        _commandLoadMetrics?.Dispose();
        _commandLoadLog?.Dispose();
        _commandLoadMetrics = metrics;
        _commandLoadLog = log;
        _commandLoadWorld = world;
        _commandLoadOrders = orders;

        // One reading of the pool for every pass, made after the fill ticks, so the threads it meets are the
        // threads that will run the measured ticks.
        _commandLoadWorkers = new WorkerBytes(_coreLoadJobs, CoreLoadThreads);

        return ACommandLoadTick(world, orders);
    }

    // core-load's world with the command module beside it. The capacities it is built with are exactly a
    // tick's load, so the queue is full at every tick and the zero bytes are measured with it full (goal.md,
    // *Done when*, item 1); every one of them is a number whoever builds the world passes in.
    private World ACommandLoadWorld(
        TimeProvider time, CoreLoadModule load, CommandLoadModule orders, MetricSampler metrics,
        JsonLinesLog log) =>
        new WorldBuilder([load, orders])
        {
            Seed = new WorldSeed(Seed),
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(time, RingCapacity, CoreLoadThreads),
            Jobs = _coreLoadJobs,
            ChunkSize = CoreLoadModule.ScenarioChunkSize,
            MaximumLiveEntityIds = load.Entities,
            StartingEntityRows = load.EntitiesPerArchetype,
            StartingEntityCommands = load.ChurnPerTick,
            TimedTickCapacity = CoreLoadMeasuredTicks,
            CheckpointInterval = CoreLoadHashesEveryTick,
            HashTickCapacity = 1,
            ChecksStoreAccess = ChecksStoreAccess,
            HashesEveryStoreEveryTick = HashesEveryStoreEveryTick,
            CommandCapacity = CommandLoadModule.OrdersPerTick,
            CommandPayloadByteCapacity = CommandLoadModule.OrdersPerTick * CommandLoadOrder.ByteCount,
            EventCapacity = CommandLoadModule.EventsPerTick,
        }.Build();

    // One tick of the scenario: the host submits the tick's thousand commands, which is the only way into a
    // world, and then the tick that applies them runs.
    private static Action<long> ACommandLoadTick(World world, CommandLoadModule orders)
    {
        // Both read once here, off the tick path: building the type's ID per submit allocates 72 bytes a
        // call, and so does a method group converted to a delegate where it is used (progress.md, T10).
        var type = CommandLoadModule.OrderId;
        CommandPayloadWriter<CommandLoadOrder> write = CommandLoadOrder.Write;

        return tick =>
        {
            // The counts the report carries are the measured ticks' alone, and the warm-up ticks before them
            // did the same work: the tick a pass starts measuring at is the one after its warm-up.
            if (tick == CoreLoadWarmUpTicks)
            {
                orders.StartCounting();
            }

            for (var sequence = 0; sequence < CommandLoadModule.OrdersPerTick; sequence++)
            {
                world.Submit(
                    type, playerSlot: 0, world.Tick, sequence, CommandLoadModule.OrderOf(sequence), write);
            }

            world.Advance();
        };
    }
}
