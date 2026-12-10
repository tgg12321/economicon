// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// One run of one scenario into a run folder: it builds the world the scenario names, advances its ticks,
/// and leaves <c>report.json</c>, <c>log.jsonl</c> and, when it was asked for it, <c>trace.json</c>
/// (design section 9). What a tick costs it is fixed: the times go into buckets, the metrics into three
/// numbers each, and the report's bytes onto the stream as they are written, so a run of a million ticks
/// holds no more than a run of ten (progress.md, T2).
/// </summary>
internal sealed class ScenarioRun : IDisposable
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

    // What each thread records while a trace is being written: enough for a few hundred ticks of a world of
    // a few dozen systems, and a bound a long run cannot pass. A run of more zones than this keeps its
    // latest ones, which is the profiler's own rule; T5's spike sizes the ring hitch capture needs.
    private const int TraceZonesPerThread = 16_384;

    // What each thread records while hitches are being captured: twice the 1,010 zones of the busiest tick
    // this branch can build, rounded up to a power of two, so a world of one more such system still loses
    // none of the start of its tick, where the cause of a hitch usually is. 64 KiB a thread (progress.md, T5).
    private const int HitchZonesPerThread = 2_048;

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

    private readonly TickTimes _tickTimes = new();
    private readonly TickTimes[] _systemTimes;
    private readonly RunMetrics _metricsOfTheRun;
    private readonly List<RunError> _errors = [];

    private ScenarioRun(
        ScenarioFile scenario, RunFolder folder, TimeProvider time, bool writesTrace, bool capturesHitches,
        int workerThreads, FileStream logFile, JsonLinesLog log, MetricSampler metrics, Profiler profiler,
        World world, ScenarioAssertions claims)
    {
        _scenario = scenario;
        _claims = claims;
        _time = time;
        _timestampFrequency = time.TimestampFrequency;
        _writesTrace = writesTrace;
        Folder = folder;
        _logFile = logFile;
        _log = log;
        _metrics = metrics;
        _profiler = profiler;
        _world = world;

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

    /// <summary>
    /// The hash the world's state last had in the run's hash trail, which is the hash of its last tick, or
    /// null where no tick closed. A sweep's report carries it per world, so two worlds can be told apart
    /// without opening either one's report.
    /// </summary>
    public ulong? FinalHash { get; private set; }

    /// <summary>What a whole tick of the run took, tick after tick: the readings the report's three numbers come off.</summary>
    public TickTimes WholeTickTimes => _tickTimes;

    /// <summary>
    /// The world the run ticks, for a host that reports what its systems took and what its stores hold -
    /// which is what a benchmark scenario over this path answers with (<c>EngineSuite</c>). Nothing writes
    /// to it but the run's own ticks.
    /// </summary>
    public World World => _world;

    /// <summary>
    /// The run's whole hash trail as one number: the fold of every tick and hash the trail carries, in the
    /// order they were written. Two runs of one seed fold alike exactly when their trails are the same, and
    /// the fold costs one multiply a checkpoint rather than the memory of the trail (TrailFingerprint), so
    /// a sweep can hold every world's trail to the trail of that seed run alone.
    /// </summary>
    public ulong TrailFold { get; private set; } = TrailFingerprint.OffsetBasis;

    /// <summary>
    /// Builds the world the scenario names and opens the run's files. Nothing has ticked when it returns.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// The world cannot be built from the modules the scenario named: a dependency one of them names is not
    /// among them, two share an ID, their constraints form a cycle, or one threw while it registered.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A claim of the scenario names state the world does not have (<see cref="ScenarioAssertions.Over"/>).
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

        // Nothing is recorded unless a trace or the hitches were asked for: a zone opened while the capture
        // is off costs one check and reads no clock (the diagnostics cost model). The rings are the
        // scheduler's, because a zone opened inside a chunk is recorded under the thread that ran it.
        var profiler = new Profiler(time, ZonesPerThread(writesTrace, capturesHitches), jobs.ThreadCount)
        {
            Capturing = writesTrace || capturesHitches,
        };
        try
        {
            // The world before the report: a scenario whose modules cannot build a world never had a report
            // to write, and the folder it leaves holds its log alone.
            var world = BuildTheWorld(scenario, modules, time, jobs, log, metrics, profiler);

            // Before the report: a scenario claiming state the world has not is a scenario that cannot run,
            // and its folder holds its log alone, as one whose modules cannot build a world does.
            var claims = ScenarioAssertions.Over(scenario, world);
            return new ScenarioRun(
                scenario, folder, time, writesTrace, capturesHitches, jobs.ThreadCount, logFile, log, metrics,
                profiler, world, claims);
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
    /// Advances one tick and records what it cost: the whole tick's time and each system's, every metric
    /// series' sample, and the world's hash where the tick is a checkpoint or the run's last.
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
            _world.Advance();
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
        return true;
    }

    /// <summary>
    /// Writes the rest of the report - whether the run passed, the times, the metrics and the errors - and
    /// the trace where one was asked for, and answers the exit code the run earned.
    /// </summary>
    public int Finish()
    {
        _report.EndTheHashTrail();
        _report.Pass(Passed);
        _report.Assertions(_claims);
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
        _report.Dispose();
        _reportFile.Dispose();
        TheHitchesGoWithTheReport();
        _metrics.Dispose();
        _log.Dispose();
        _logFile.Dispose();
    }

    // A ring for a trace and a ring for hitches are the same ring: a run asked for both keeps the larger,
    // and a run asked for neither records nothing at all.
    private static int ZonesPerThread(bool writesTrace, bool capturesHitches) =>
        writesTrace ? TraceZonesPerThread : capturesHitches ? HitchZonesPerThread : TheLatestTickAlone;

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

    // A checkpoint tick is the hash the world has just recorded; the run's last tick, when the interval does
    // not reach it, is taken from the world as it stands, which records nothing and hashes only the stores
    // that were written since their last hash.
    private void RecordTheHash(long tick)
    {
        if (tick % _scenario.Settings.CheckpointInterval == 0)
        {
            FinalHash = _world.FinalStateHash();
            TrailedTheHashOf(tick);
        }
        else if (tick == _scenario.Ticks - 1)
        {
            FinalHash = _world.StateHashNow();
            TrailedTheHashOf(tick);
        }
    }

    // Into the report and into the fold, which is the whole trail as one number.
    private void TrailedTheHashOf(long tick)
    {
        var hash = FinalHash!.Value;
        _report.HashTick(tick, hash);
        TrailFold = TrailFingerprint.Folded(TrailFingerprint.Folded(TrailFold, (ulong)tick), hash);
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
