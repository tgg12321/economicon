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
/// <c>report.json</c>, <c>log.jsonl</c>, <c>commands.ecmd</c>, <c>replay.erpl</c> and, when it was asked for
/// it, <c>trace.json</c> (design section 9). What a tick costs it is fixed: the times go into buckets, the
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

    private readonly ScenarioFile _scenario;
    private readonly TimeProvider _time;
    private readonly long _timestampFrequency;
    private readonly bool _writesTrace;

    private readonly FileStream _logFile;
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly Profiler _profiler;
    private readonly World _world;

    private readonly FileStream _reportFile;
    private readonly RunReport _report;
    private readonly HitchCapture? _hitches;
    private readonly ScenarioAssertions _claims;

    private readonly PlayedWorld _played;

    private readonly TickTimes _tickTimes = new();
    private readonly TickTimes[] _systemTimes;
    private readonly RunMetrics _metricsOfTheRun;
    private readonly List<RunError> _errors = [];

    private ScenarioRun(
        ScenarioFile scenario, RunFolder folder, TimeProvider time, bool writesTrace, bool capturesHitches,
        int workerThreads, FileStream logFile, JsonLinesLog log, MetricSampler metrics, Profiler profiler,
        World world, ScenarioAssertions claims, PlayedWorld played, ScriptedCommands scripted)
    {
        _scenario = scenario;
        _claims = claims;
        _scripted = scripted;
        _commands = new CommandTally(scenario.Slots, CommandTally.DefaultRejectedLimit);
        _time = time;
        _timestampFrequency = time.TimestampFrequency;
        _writesTrace = writesTrace;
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
        _report = RunReport.Opened(_reportFile, scenario, folder, writesTrace, workerThreads);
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
    /// <exception cref="IOException">The run folder already holds a file of one of the run's names.</exception>
    public static ScenarioRun Start(
        ScenarioFile scenario, IModule[] modules, RunFolder folder, TimeProvider time, JobScheduler jobs,
        bool writesTrace, bool capturesHitches)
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
            // The world before the report: a scenario whose modules cannot build a world never had a report
            // to write, and the folder holds its log alone. The builder is kept: the replay records it.
            var builder = TheWorldBuilderOf(scenario, modules, time, jobs, log, metrics, profiler);
            var world = builder.Build();

            // Before the report: a scenario claiming state the world has not is a scenario that cannot run,
            // and its folder holds its log alone, as one whose modules cannot build a world does.
            var claims = ScenarioAssertions.Over(scenario, world);

            // Before the report, as the claims are: an order the world cannot take is wrong with the
            // scenario file, and the folder it leaves holds its log alone.
            var scripted = ScriptedCommands.Over(scenario, world);

            // After the world, because the log's header names the command types the world's modules
            // registered, and before the report, which says the run left these files.
            var played = ThePlayedWorldOf(builder, world, modules, folder, scenario.Slots);
            try
            {
                return new ScenarioRun(
                    scenario, folder, time, writesTrace, capturesHitches, jobs.ThreadCount, logFile, log,
                    metrics, profiler, world, claims, played, scripted);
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
            _log.Flush();
            return false;
        }

        var closed = _time.GetTimestamp();
        var nanoseconds = ScenarioMeasurement.Nanoseconds(closed - started, _timestampFrequency);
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
    /// Writes every command and checkpoint the run has recorded out to its replay file, so a reader can play
    /// the run back while it is still open. <see cref="Finish"/> does this itself; a caller that plays a run
    /// back before it ends asks for it here, since finishing closes the run's report.
    /// </summary>
    public void FlushTheReplay() => _played.FlushTheReplay();

    /// <summary>
    /// Writes the rest of the report - whether the run passed, the times, the metrics and the errors - and
    /// the trace where one was asked for, and answers the exit code the run earned.
    /// </summary>
    public int Finish()
    {
        // Before the report, so a reader that opens the report and then the replay or the command log it
        // names finds every command of every tick the report counts.
        _played.FlushTheReplay();
        _report.EndTheHashTrail();
        _report.Pass(Passed);
        _report.Assertions(_claims);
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

        // An engine error is the heavier answer: a run that broke says so, whatever its claims came to.
        return _errors.Count > 0
            ? ExitCode.EngineError
            : _claims.Held ? ExitCode.Ok : ExitCode.ScenarioFailed;
    }

    /// <summary>The engine errors the run met, each naming its tick, its system and that system's module.</summary>
    public IReadOnlyList<RunError> Errors => _errors;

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

    // The two files a run records what happened into, over the world its builder built. The replay names
    // what the builder was given and the modules the run loaded, in the order the scenario named them and at
    // the versions it loaded: a replay plays back only against those (design section 6).
    private static PlayedWorld ThePlayedWorldOf(
        WorldBuilder builder, World world, IModule[] modules, RunFolder folder, int slots)
    {
        var named = new ReplayModule[modules.Length];
        for (var order = 0; order < modules.Length; order++)
        {
            named[order] = new ReplayModule(modules[order].Id, modules[order].Version);
        }

        return PlayedWorld.Of(world, folder, slots, ReplayWorldInputs.Of(builder), named);
    }

    private static WorldBuilder TheWorldBuilderOf(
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
            CheckpointInterval = scenario.Settings.CheckpointInterval,
            HashTickCapacity = TheLatestHashTickAlone,
        };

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

    // Which system was running: the one whose ID the world set on the log when it started it, which it
    // leaves there when the system throws.
    private RunError TheErrorOf(long tick, Exception failure)
    {
        var system = _log.System;
        return new RunError(tick, system, ModuleOf(system), failure.Message);
    }

    private string ModuleOf(string system)
    {
        for (var order = 0; order < _world.SystemCount; order++)
        {
            if (string.Equals(_world.GetSystem(order).ToString(), system, StringComparison.Ordinal))
            {
                return _world.GetModule(order).ToString();
            }
        }

        // A line written between two ticks belongs to no system, so neither does what failed there.
        return "";
    }
}
