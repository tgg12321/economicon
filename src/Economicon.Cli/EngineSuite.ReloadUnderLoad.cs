// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The suite's hot-reload scenario, <c>engine:reload-under-load</c>: <c>core-load</c>'s world, on the same
/// eight threads and over the same ticks, while an editor saves one file of the patched content pack set and
/// the reload it starts is prepared in the background and swapped in at a tick boundary
/// (<see cref="ReloadUnderLoad"/>). Its tick times are read against <c>core-load</c>'s, which is the world
/// without the reload, so what the reload costs a running world is the difference between the two.
/// </summary>
public sealed partial class EngineSuite
{
    /// <summary>The scenario's name in the suite and in the baselines.</summary>
    public const string ReloadUnderLoadName = $"{Name}:reload-under-load";

    // The goal sets this scenario one tick limit: no tick over the hitch limit core-load is held to
    // (work/m3-hot-reload/goal.md, *Performance*). A median or a 99th percentile of its own would be a budget
    // nobody approved, so both are the suite's "no budget here" reading, as the diagnostics variants use.
    // Read as a property, not a static field: core-load's budget is initialized in a file of its own, and the
    // order static fields of a partial class are initialized across its files is not fixed.
    private static TickBudget ReloadUnderLoadBudget =>
        new(Median: TimeSpan.MaxValue, Percentile99: TimeSpan.MaxValue, Maximum: CoreLoadBudget.Maximum);

    private ContentReadLoad? _reloadUnderLoadContent;
    private MetricSampler? _reloadUnderLoadMetrics;
    private JsonLinesLog? _reloadUnderLoadLog;
    private World? _reloadUnderLoadWorld;
    private WorkerBytes? _reloadUnderLoadWorkers;
    private ReloadUnderLoad? _reloadUnderLoad;

    // The scenario as the suite hands it over. The report carries the two times the goal limits beside the
    // tick times, and a fault line for every way the pass was not the reload it claims to have measured.
    private BenchmarkScenario ReloadUnderLoadScenario() =>
        new(ReloadUnderLoadName,
            CoreLoadWarmUpTicks,
            CoreLoadMeasuredTicks,
            ReloadUnderLoadBudget,
            StartReloadUnderLoad)
        {
            ParallelWork = CoreLoadWork,
            Systems = () => SystemTimesOf(_reloadUnderLoadWorld),

            // The reload's own threads are not read here: the background load is meant to allocate, which is
            // why it runs there, and its bytes are reported by the allocation test instead
            // (ReloadSwapAllocationTests). The pool the tick hands its chunks to is held to zero as
            // core-load's is.
            AllocatedOnOtherThreads = () => _reloadUnderLoadWorkers?.Read() ?? 0,
            StateHashes = () => StateHashesOf(_reloadUnderLoadWorld),
            Counts = ReloadUnderLoadCounts,
            Faults = () => _reloadUnderLoad?.Faults() ?? [],
            Produced = () => _reloadUnderLoad?.Produced ?? string.Empty,
        };

    // What the report carries before a pass has run: the scenario is asked for its counts once the pass ends,
    // but the suite hands the same scenario list out before that.
    private static readonly Dictionary<string, long> NoReloadCounts = new(StringComparer.Ordinal);

    private IReadOnlyDictionary<string, long> ReloadUnderLoadCounts() => _reloadUnderLoad?.Counts() ?? NoReloadCounts;

    // A pass of its own for every start, as core-load has. The mod pack is written and checked here, which is
    // also what puts back the value the pass before this one raised: BenchPackFixture rewrites a folder whose
    // bytes differ from the pack it is given, so every pass saves over the same pristine file.
    private Action<long> StartReloadUnderLoad(TimeProvider time)
    {
        DisposeReloadUnderLoad();
        _reloadUnderLoadContent ??= new ContentReadLoad();
        var content = new PatchedContentLoad(_reloadUnderLoadContent, ReloadUnderLoad.Folder);

        var metrics = new MetricSampler(RingCapacity);
        var log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information);
        var world = ACoreLoadWorldFilledToSize(time, new CoreLoadModule(), metrics, log, ChecksStoreAccess);

        _reloadUnderLoadMetrics = metrics;
        _reloadUnderLoadLog = log;
        _reloadUnderLoadWorld = world;

        // Made after the fill ticks, as core-load's is, so the threads it meets are the threads that will run
        // the measured ticks.
        _reloadUnderLoadWorkers = new WorkerBytes(_coreLoadJobs, CoreLoadThreads);

        // The save lands on the first measured tick, so the whole wait - the quiet window, the load and the
        // wait for a boundary - is inside the ticks the pass measures and the swap has a timed tick to land on.
        var reload = new ReloadUnderLoad(world, content, CoreLoadWarmUpTicks, time);
        _reloadUnderLoad = reload;
        return reload.RunTick;
    }

    // The editor thread and the watcher of the pass before this one, which hold a thread each until they go,
    // and that pass's sampler and log, whose writer has a thread of its own.
    private void DisposeReloadUnderLoad()
    {
        _reloadUnderLoad?.Dispose();
        _reloadUnderLoad = null;
        _reloadUnderLoadMetrics?.Dispose();
        _reloadUnderLoadLog?.Dispose();
    }
}
