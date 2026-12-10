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

    // No scenario spawns entities yet, which needs a setting of its own (T8); the world holds the fewest IDs
    // an allocator is built with.
    private const int MaximumLiveEntityIds = 1;

    // What a system that splits its work is handed for a chunk: the size the jobs-load scenario measured as
    // the fastest (work/m1-jobs/progress.md, T1), as diag hands its world. It is part of what a run computes.
    private const int ChunkSize = JobsLoad.ScenarioChunkSize;

    // What each thread records while a trace is being written: enough for a few hundred ticks of a world of
    // a few dozen systems, and a bound a long run cannot pass. A run of more zones than this keeps its
    // latest ones, which is the profiler's own rule; T5's spike sizes the ring hitch capture needs.
    private const int TraceZonesPerThread = 16_384;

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
    private readonly ScenarioAssertions _claims;

    private readonly TickTimes _tickTimes = new();
    private readonly TickTimes[] _systemTimes;
    private readonly MetricRange[] _metricRanges;
    private readonly int[] _metricsInNameOrder;
    private readonly List<RunError> _errors = [];
    private bool _metricsWereSampled;

    private ScenarioRun(
        ScenarioFile scenario, RunFolder folder, TimeProvider time, bool writesTrace, FileStream logFile,
        JsonLinesLog log, MetricSampler metrics, Profiler profiler, World world, ScenarioAssertions claims)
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

        _metricRanges = new MetricRange[_metrics.SeriesCount];
        _metricsInNameOrder = SeriesInNameOrder(_metrics);
        _reportFile = folder.CreateFile(RunFiles.Report);
        _report = RunReport.Opened(_reportFile, scenario, folder, writesTrace);
    }

    /// <summary>The folder the run writes into.</summary>
    public RunFolder Folder { get; }

    /// <summary>How many ticks the run has advanced, which is every one of them unless a tick failed.</summary>
    public long TicksRun => _world.Tick;

    /// <summary>How many systems the run's world ticks.</summary>
    public int SystemCount => _world.SystemCount;

    /// <summary>
    /// Whether the run held: no engine error stopped a tick, and every claim the scenario made was reached
    /// and true.
    /// </summary>
    public bool Passed => _errors.Count == 0 && _claims.Held;

    /// <summary>The claims the scenario made, as far as the run has answered them.</summary>
    public ReadOnlySpan<JudgedAssertion> Claims => _claims.All;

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
        bool writesTrace)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(jobs);

        var logFile = folder.CreateFile(RunFiles.Log);
        var log = new JsonLinesLog(logFile, world: 1, LogLevel.Information);
        var metrics = new MetricSampler(TheLatestTickAlone);

        // Nothing is recorded unless a trace was asked for: a zone opened while the capture is off costs one
        // check and reads no clock (the diagnostics cost model). T6 switches it on for a hitch too.
        var profiler = new Profiler(time, writesTrace ? TraceZonesPerThread : TheLatestTickAlone, JobThreads.Default)
        {
            Capturing = writesTrace,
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
                scenario, folder, time, writesTrace, logFile, log, metrics, profiler, world, claims);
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
        _tickTimes.Add(ScenarioMeasurement.Nanoseconds(closed - started, _timestampFrequency));
        for (var order = 0; order < _systemTimes.Length; order++)
        {
            _systemTimes[order].Add(ScenarioMeasurement.Nanoseconds(
                _world.GetSystemTime(order, timedTick: 0), _timestampFrequency));
        }

        RecordTheMetrics();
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
        _report.Metrics(_metrics, _metricsInNameOrder, _metricRanges);
        _report.Errors(_errors);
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
            MaximumLiveEntityIds = MaximumLiveEntityIds,
            TimedTickCapacity = TheLatestTickAlone,

            // The world hashes its stores at the scenario's checkpoints and nowhere else, which is what the
            // interval is for; the run's last tick is hashed by World.StateHashNow when it is not one.
            HashInterval = scenario.Settings.CheckpointInterval,
            HashTickCapacity = TheLatestHashTickAlone,
        }.Build();

    // The sampler holds its series in the order their instruments were created, which depends on the order
    // code happened to run in. Ordinal order of the names is the same for every run, machine and culture, as
    // the metrics file of econ diag writes them (MetricJson).
    private static int[] SeriesInNameOrder(MetricSampler sampler)
    {
        var names = new string[sampler.SeriesCount];
        var series = new int[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = sampler.GetSeriesName(i);
            series[i] = i;
        }

        Array.Sort(names, series, StringComparer.Ordinal);
        return series;
    }

    private void RecordTheMetrics()
    {
        for (var series = 0; series < _metricRanges.Length; series++)
        {
            var value = _metrics.GetValue(series, sample: 0);
            _metricRanges[series] = _metricsWereSampled ? _metricRanges[series].And(value) : MetricRange.Of(value);
        }

        _metricsWereSampled = true;
    }

    // A checkpoint tick is the hash the world has just recorded; the run's last tick, when the interval does
    // not reach it, is taken from the world as it stands, which records nothing and hashes only the stores
    // that were written since their last hash.
    private void RecordTheHash(long tick)
    {
        if (tick % _scenario.Settings.CheckpointInterval == 0)
        {
            _report.HashTick(tick, _world.FinalStateHash());
        }
        else if (tick == _scenario.Ticks - 1)
        {
            _report.HashTick(tick, _world.StateHashNow());
        }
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
