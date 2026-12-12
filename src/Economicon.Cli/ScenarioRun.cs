// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// One run of one scenario into a run folder: it builds the world the scenario names, plays its ticks
/// inside a one-player session over loopback (<see cref="OnePlayerSession"/>, principle 6), and leaves
/// <c>report.json</c>, <c>log.jsonl</c>, <c>commands.ecmd</c> and, when it was asked for it,
/// <c>trace.json</c> (design section 9). What a tick costs it is fixed: the times go into buckets, the
/// metrics into three numbers each, and the report's and the command log's bytes onto their streams as they
/// are written, so a run of a million ticks holds no more than a run of ten (progress.md, T2 and T5).
/// </summary>
internal sealed partial class ScenarioRun : IDisposable
{
    // The world keeps the latest tick's times and metric samples alone: the run reads both as every tick
    // closes and puts what it keeps into its own buckets and ranges.
    private const int TheLatestTickAlone = 1;

    // The hash trail's ring, for the same reason: a checkpoint tick is written into the report as it closes,
    // so the world never carries the checkpoints already written.
    private const int TheLatestHashTickAlone = 1;

    // What a system that splits its work is handed for a chunk: the size the jobs-load scenario measured as
    // the fastest (work/m1-jobs/progress.md, T1), as diag hands its world. It is part of what a run computes.
    private const int ChunkSize = JobsLoad.ScenarioChunkSize;

    // What one chunk of a kept snapshot holds before it is compressed, as the autosave-load scenario writes
    // its own (EngineSuite.AutosaveLoad): well inside the largest chunk econ inspect will read back.
    private const int SnapshotChunkBytes = 256 * 1024;

    private readonly ScenarioFile _scenario;
    private readonly TimeProvider _time;
    private readonly long _timestampFrequency;
    private readonly bool _writesTrace;
    private readonly bool _keepsSnapshot;

    private readonly FileStream _logFile;
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly Profiler _profiler;
    private readonly World _world;

    private readonly FileStream _reportFile;
    private readonly RunReport _report;
    private readonly HitchCapture? _hitches;
    private readonly ScenarioAssertions _claims;
    private readonly RunWatches? _watches;

    private readonly PlayedWorld _played;

    private readonly TickTimes _tickTimes = new();
    private readonly TickTimes[] _systemTimes;
    private readonly RunMetrics _metricsOfTheRun;

    private ScenarioRun(
        ScenarioFile scenario, RunFolder folder, TimeProvider time, bool writesTrace, bool capturesHitches,
        bool keepsSnapshot, int workerThreads, FileStream logFile, JsonLinesLog log, MetricSampler metrics,
        Profiler profiler, World world, ScenarioAssertions claims, RunWatches? watches,
        PlayedWorld played, ScriptedCommands scripted)
    {
        _scenario = scenario;
        _claims = claims;
        _watches = watches;
        _scripted = scripted;
        _commands = new CommandTally(scenario.Slots, CommandTally.DefaultRejectedLimit);
        _time = time;
        _timestampFrequency = time.TimestampFrequency;
        _writesTrace = writesTrace;
        _keepsSnapshot = keepsSnapshot;
        Folder = folder;
        _logFile = logFile;
        _log = log;
        _metrics = metrics;
        _profiler = profiler;
        _world = world;
        _played = played;

        _systemTimes = new TickTimes[_world.SystemCount];
        for (var order = 0; order < _systemTimes.Length; order++)
        {
            _systemTimes[order] = new TickTimes();
        }

        _metricsOfTheRun = RunMetrics.Over(_metrics);
        _reportFile = folder.CreateFile(RunFiles.Report);
        _report = RunReport.Opened(
            _reportFile, scenario, folder, writesTrace, keepsSnapshot, workerThreads);
        _hitches = capturesHitches
            ? new HitchCapture(
                folder.CreateFile(RunFiles.Hitches, FileAccess.ReadWrite),
                profiler,
                scenario.Settings.HitchBudgetMicroseconds,
                scenario.Settings.HitchLimit)
            : null;
    }

    /// <summary>The folder the run writes into.</summary>
    public RunFolder Folder { get; }

    /// <summary>
    /// The file the run leaves the world it ended with in, or null where it was not asked to keep one.
    /// </summary>
    public string? KeptSnapshot => _keepsSnapshot ? RunFiles.Snapshot : null;

    /// <summary>
    /// The watches the run was asked for and what they have seen, or null where it was asked for none.
    /// </summary>
    public RunWatches? Watches => _watches;

    /// <summary>How many ticks the run has advanced, which is every one of them unless a tick failed.</summary>
    public long TicksRun => _world.Tick;

    /// <summary>How many systems the run's world ticks.</summary>
    public int SystemCount => _world.SystemCount;

    /// <summary>
    /// The most bytes the run's writers have held at once, which is what shows a run writes its report as it
    /// goes: the flush bound and the one entry that reached it, however long the run or however many hitches
    /// it captured (goal.md, Hitch capture).
    /// </summary>
    public long MostBytesBuffered => long.Max(_report.MostBytesBuffered, _hitches?.MostBytesBuffered ?? 0);

    /// <summary>
    /// The session the run's world is played inside (<see cref="PlayedWorld.Session"/>). Nothing but the
    /// run's own ticks advances it.
    /// </summary>
    public PlaySession Session => _played.Session;

    /// <summary>
    /// Whether the run held: no engine error stopped a tick, and every claim the scenario made was reached
    /// and true.
    /// </summary>
    public bool Passed => _errors.Count == 0 && _claims.Held;

    /// <summary>The claims the scenario made, as far as the run has answered them.</summary>
    public ReadOnlySpan<JudgedAssertion> Claims => _claims.All;

    /// <summary>How many of the scenario's claims did not hold.</summary>
    public int FailedClaims
    {
        get
        {
            var failed = 0;
            foreach (var claim in _claims.All)
            {
                if (!claim.Held)
                {
                    failed++;
                }
            }

            return failed;
        }
    }

    /// <summary>What a whole tick of the run took, tick after tick: the readings the report's three numbers come off.</summary>
    public TickTimes WholeTickTimes => _tickTimes;

    /// <summary>
    /// The world the run ticks, for a host that reports what its systems took and what its stores hold -
    /// which is what a benchmark scenario over this path answers with (<c>EngineSuite</c>). Nothing writes
    /// to it but the run's own ticks.
    /// </summary>
    public World World => _world;

    /// <summary>
    /// Builds the world the scenario names and opens the run's files. Nothing has ticked when it returns.
    /// A run that <paramref name="keepsSnapshot"/> asks for writes the world it ends with into its folder
    /// when it finishes, which the report says it will from its first line. Each query in
    /// <paramref name="watches"/> is watched from the values the built world holds, and every change
    /// goes into the run's log as the tick that made it closes.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// The world cannot be built from the modules the scenario named: a dependency one of them names is not
    /// among them, two share an ID, their constraints form a cycle, or one threw while it registered.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A claim of the scenario names state the world does not have (<see cref="ScenarioAssertions.Over"/>),
    /// or an order it scripts names a command type the world has not or carries bytes that are not that
    /// type's input (<see cref="ScriptedCommands.Over"/>).
    /// </exception>
    /// <exception cref="ArgumentException">
    /// One of the watches names state this world cannot watch (<see cref="RunWatches.Over"/>).
    /// </exception>
    /// <exception cref="IOException">The run folder already holds a file of one of the run's names.</exception>
    public static ScenarioRun Start(
        ScenarioFile scenario, IModule[] modules, RunFolder folder, TimeProvider time, JobScheduler jobs,
        bool writesTrace, bool capturesHitches, bool keepsSnapshot = false,
        IReadOnlyList<StateQuery>? watches = null, long watchesFrom = 0)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(jobs);

        var logFile = folder.CreateFile(RunFiles.Log);
        var log = new JsonLinesLog(logFile, world: 1, LogLevel.Information);
        var metrics = new MetricSampler(TheLatestTickAlone);

        var profiler = TheProfilerOf(time, jobs, writesTrace, capturesHitches);
        try
        {
            // Everything that can refuse the run comes before the report: modules that cannot build a
            // world, a claim or a watch on state the world has not, an order the world cannot take.
            // Such a run never had a report to write, and the folder it leaves holds its log alone.
            // The watches are set here, so the first tick is compared against the world as it was built.
            var world = BuildTheWorld(scenario, modules, time, jobs, log, metrics, profiler);
            var claims = ScenarioAssertions.Over(scenario, world);
            var watching = RunWatches.Over(
                world, log, watches ?? [], watchesFrom, scenario.Settings.PageSize);
            var scripted = ScriptedCommands.Over(scenario, world);

            // After the world, because the log's header names the command types the world's modules
            // registered, and before the report, which says the run left this file.
            var played = PlayedWorld.Of(world, folder, scenario.Slots);
            try
            {
                return new ScenarioRun(
                    scenario, folder, time, writesTrace, capturesHitches, keepsSnapshot, jobs.ThreadCount,
                    logFile, log, metrics, profiler, world, claims, watching, played, scripted);
            }
            catch
            {
                played.Dispose();
                throw;
            }
        }
        catch
        {
            // Whatever the modules did, the files this run had opened are closed: a host that is told the
            // scenario cannot run holds none of them. The log before the stream it writes.
            metrics.Dispose();
            log.Dispose();
            logFile.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Plays one tick and records what it cost: the whole tick's time and each system's, every metric
    /// series' sample, and the world's hash where the tick is a checkpoint or the run's last. The tick's
    /// turn is gathered, sent over the loopback transport, polled back, applied and recorded inside the
    /// time the tick is measured over, because that is what a tick of a played world costs.
    /// </summary>
    /// <returns>
    /// Whether the tick ran. A tick whose system threw is an engine error: it is in the report with its
    /// tick, its system and that system's module, and the run is over.
    /// </returns>
    public bool AdvanceTick()
    {
        var tick = _world.Tick;
        var started = _time.GetTimestamp();
        try
        {
            _played.PlayOneTick();
        }
        catch (Exception failure)
        {
            // The load boundary a host has around a module's code, as WorldBuilder has around Register: what
            // a system of the engine or of a mod threw is this run's engine error, named with where it
            // happened, and never a stack trace a shell has to read. The log is put on its file here, so
            // every line the failed tick wrote is in it.
            _errors.Add(TheErrorOf(tick, failure));

            // After the error, which reads the system the log carries, and before the flush: the
            // changes the failed tick made are in the log with every line it wrote.
            _watches?.TickClosed();
            _log.Flush();
            return false;
        }

        var closed = _time.GetTimestamp();
        var nanoseconds = ScenarioMeasurement.Nanoseconds(closed - started, _timestampFrequency);

        // Outside the time the tick is measured over: what a watch costs to write is the run's own
        // work, not the tick's, and a scenario is timed as one nobody watched.
        _watches?.TickClosed();

        _tickTimes.Add(nanoseconds);
        _hitches?.TickClosed(tick, started, nanoseconds);
        for (var order = 0; order < _systemTimes.Length; order++)
        {
            _systemTimes[order].Add(ScenarioMeasurement.Nanoseconds(
                _world.GetSystemTime(order, timedTick: 0), _timestampFrequency));
        }

        _metricsOfTheRun.RecordTheTick();
        RecordTheHash(tick);
        _claims.Judge(tick, _world);
        TheOrdersOf(tick);
        return true;
    }

    /// <summary>
    /// Writes the rest of the report - whether the run passed, the times, the metrics and the errors - and
    /// the trace where one was asked for, and answers the exit code the run earned.
    /// </summary>
    public int Finish()
    {
        // Before the report, so a reader that opens the report and then the log it names finds every command
        // of every tick the report counts.
        _played.FlushTheLog();
        _report.EndTheHashTrail();
        _report.Pass(Passed);
        _report.Assertions(_claims);
        _report.Watches(_watches);
        _report.Commands(_commands);
        _report.TickTimes(_tickTimes);
        _report.Systems(_world, _systemTimes);
        _report.Metrics(_metricsOfTheRun);
        _report.Errors(_errors);
        _report.Hitches(_hitches);
        _report.Close();

        if (_writesTrace)
        {
            using var traceFile = Folder.CreateFile(RunFiles.Trace);
            ChromeTrace.Write(_profiler, traceFile);
        }

        // The world as the last tick left it, kept whether the run passed or not: the state a run that
        // failed its claims ended with is the state worth looking at.
        if (_keepsSnapshot)
        {
            using var snapshotFile = Folder.CreateFile(RunFiles.Snapshot);
            WorldSnapshot.Of(_world).WriteTo(snapshotFile, SnapshotChunkBytes);
        }

        // An engine error is the heavier answer: a run that broke says so, whatever its claims came to.
        return _errors.Count > 0
            ? ExitCode.EngineError
            : _claims.Held ? ExitCode.Ok : ExitCode.ScenarioFailed;
    }

    // The log before the stream it writes: its own thread ends once every line is in the stream.
    public void Dispose()
    {
        _played.Dispose();
        _report.Dispose();
        _reportFile.Dispose();
        TheHitchesGoWithTheReport();
        _metrics.Dispose();
        _log.Dispose();
        _logFile.Dispose();
    }

    private static World BuildTheWorld(
        ScenarioFile scenario, IModule[] modules, TimeProvider time, JobScheduler jobs, JsonLinesLog log,
        MetricSampler metrics, Profiler profiler) =>
        new WorldBuilder(modules)
        {
            Seed = scenario.Seed,
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = profiler,
            Jobs = jobs,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = scenario.Settings.MaximumEntities,

            // Sized for every entity the scenario says its world may hold, in every archetype and in one
            // tick's commands: a tick that grows a table or a command buffer allocates, and a tick of a
            // simulation allocates nothing (.claude/rules/performance.md). A scenario that spawns none says
            // one entity and pays for one row.
            StartingEntityRows = scenario.Settings.MaximumEntities,
            StartingEntityCommands = scenario.Settings.MaximumEntities,
            TimedTickCapacity = TheLatestTickAlone,

            // The world hashes its stores at the scenario's checkpoints and nowhere else, which is what the
            // interval is for; the run's last tick is hashed by World.StateHashNow when it is not one.
            HashInterval = scenario.Settings.CheckpointInterval,
            HashTickCapacity = TheLatestHashTickAlone,
        }.Build();

    // The hitches were spliced into the report when the run ended, and a run folder a reader sees holds the
    // files the format names and nothing else (docs/formats/report-file.md).
    private void TheHitchesGoWithTheReport()
    {
        if (_hitches is null)
        {
            return;
        }

        _hitches.Dispose();
        File.Delete(Folder.PathOf(RunFiles.Hitches));
    }
}
