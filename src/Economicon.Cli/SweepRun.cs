// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Cli;

/// <summary>
/// One sweep: the scenario run once per seed, every world in this process and on one worker pool, each
/// world into a folder of its own under the sweep's, and all of them into the sweep's own report as they
/// finish (design section 4.5). The worlds run one after another on the whole pool rather than side by side
/// on a thread each, so each one reaches exactly the state <c>econ run</c> gives it alone and the pool is
/// never divided (progress.md, T9).
/// </summary>
internal sealed class SweepRun : IDisposable
{
    private readonly ScenarioFile _scenario;
    private readonly ModuleCatalog _catalog;
    private readonly RunOptions _options;
    private readonly TimeProvider _time;
    private readonly JobScheduler _jobs;
    private readonly FileStream _reportFile;
    private readonly SweepReport _report;

    // Every tick of every world, so the sweep's own three numbers cost no reading per tick of its own.
    private readonly TickTimes _everyTick = new();

    private readonly bool _ownsThePool;

    private SweepRun(
        ScenarioFile scenario, ModuleCatalog catalog, RunOptions options, TimeProvider time, JobScheduler jobs,
        bool ownsThePool, RunFolder folder, FileStream reportFile, SweepReport report)
    {
        _ownsThePool = ownsThePool;
        _scenario = scenario;
        _catalog = catalog;
        _options = options;
        _time = time;
        _jobs = jobs;
        Folder = folder;
        _reportFile = reportFile;
        _report = report;
    }

    /// <summary>The sweep's own run folder, which holds its report and every world's folder.</summary>
    public RunFolder Folder { get; }

    /// <summary>
    /// Makes the sweep's run folder, opens its report and starts the one worker pool its worlds share. The
    /// thread count is the command line's, else the scenario's setting, else the host's default, exactly as
    /// one run's is.
    /// </summary>
    /// <exception cref="IOException">The runs folder cannot be made or written in.</exception>
    public static SweepRun Opened(
        ScenarioFile scenario, SeedRange seeds, RunOptions options, TimeProvider time, ModuleCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(catalog);

        var jobs = new JobScheduler(
            options.JobThreads ?? scenario.Settings.WorkerThreads ?? JobThreads.Default);
        try
        {
            return OpenedOn(jobs, ownsThePool: true, scenario, seeds, options, time, catalog);
        }
        catch
        {
            jobs.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The same sweep on a pool somebody else made and keeps: how a benchmark sweeps on the pool its other
    /// scenarios ran on, so the sweep and the same worlds run alone are measured against the same eight
    /// threads (<c>EngineSuite</c>, goal.md, <c>Performance</c>).
    /// </summary>
    /// <exception cref="IOException">The runs folder cannot be made or written in.</exception>
    public static SweepRun OpenedOn(
        JobScheduler jobs, ScenarioFile scenario, SeedRange seeds, RunOptions options, TimeProvider time,
        ModuleCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(catalog);

        return OpenedOn(jobs, ownsThePool: false, scenario, seeds, options, time, catalog);
    }

    private static SweepRun OpenedOn(
        JobScheduler jobs, bool ownsThePool, ScenarioFile scenario, SeedRange seeds, RunOptions options,
        TimeProvider time, ModuleCatalog catalog)
    {
        var folder = RunFolder.New(options.RunsFolder, time);
        var reportFile = folder.CreateFile(RunFiles.Report);
        try
        {
            var report = SweepReport.Opened(reportFile, scenario, folder, seeds, jobs.ThreadCount);
            return new SweepRun(
                scenario, catalog, options, time, jobs, ownsThePool, folder, reportFile, report);
        }
        catch
        {
            reportFile.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Runs the world of one seed to its end and writes its row into the sweep's report. A world that fails
    /// a claim or breaks is reported and is not the sweep's last: a sweep is how a seed that breaks is
    /// found, so every seed of the range is run.
    /// </summary>
    /// <exception cref="Economicon.Sim.WorldLoadException">
    /// The world cannot be built from the modules the scenario named, which is true of every seed.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A claim of the scenario names state no world of it has, which is true of every seed.
    /// </exception>
    public SweptWorld RunTheWorld(ulong seed)
    {
        var ofThisSeed = _scenario with { Seed = new WorldSeed(seed) };
        using var run = ScenarioRun.Start(
            ofThisSeed,
            _catalog.Build(ofThisSeed),
            Folder.Under(FolderNameOf(seed)),
            _time,
            _jobs,
            _options.WritesTrace,
            _options.CapturesHitches);

        // Around the ticks alone, not around the world's building or its report: a tick of a simulation
        // allocates nothing, and a sweep's worlds are the one place that cannot be seen from outside, since
        // every world of a sweep is built and finished inside it (EngineSuite.SweepLoad.cs).
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        for (var tick = 0; tick < ofThisSeed.Ticks && run.AdvanceTick(); tick++)
        {
            // Every tick's own work is the world's: its report records what the tick cost as it goes.
        }

        BytesAllocatedInTicks += GC.GetAllocatedBytesForCurrentThread() - allocated;
        run.Finish();
        var world = SweptWorld.Of(seed, run);
        TrailFoldOfTheLastWorld = run.TrailFold;
        _report.World(world, run.WholeTickTimes);
        _everyTick.AddAll(run.WholeTickTimes);
        return world;
    }

    /// <summary>
    /// The bytes the ticks of the sweep's worlds have allocated on this thread so far: none, in a sweep of
    /// worlds whose systems keep the zero-allocation rule, however many worlds it has run.
    /// </summary>
    public long BytesAllocatedInTicks { get; private set; }

    /// <summary>
    /// The whole hash trail of the world the sweep ran last, as one number
    /// (<see cref="ScenarioRun.TrailFold"/>): what says a swept world reached exactly the state that seed
    /// reaches run alone. Zero before any world has run.
    /// </summary>
    public ulong TrailFoldOfTheLastWorld { get; private set; }

    /// <summary>Writes the sweep's totals and its own tick times, and ends the report.</summary>
    public void Finish(SweepTotals totals)
    {
        _report.Finish(totals, _everyTick);
        _report.Close();
    }

    public void Dispose()
    {
        _report.Dispose();
        _reportFile.Dispose();
        if (_ownsThePool)
        {
            _jobs.Dispose();
        }
    }

    // Named by the seed, so a reader looking for the world that broke opens the folder the seed names and a
    // sweep's folders read the same on every machine.
    private static string FolderNameOf(ulong seed) =>
        string.Create(CultureInfo.InvariantCulture, $"seed-{seed}");
}
