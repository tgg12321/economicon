// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a run adds to a tick: the tick's own time and each system's into buckets, every metric series into
/// three numbers, and a checkpoint's hash into the report as it goes. None of it may allocate, or a run of
/// any length would collect garbage mid-tick and the report would be the hitch it is there to find.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class RunAllocationTests
{
    // Every tick a checkpoint, which is the most a run can ask of itself: the hash of the world's state is
    // taken and one trail entry is written into the report on every single tick.
    private const string DiagLoadHashedEveryTick = """
        {
          "formatVersion": 1,
          "name": "test:diag-load",
          "modules": [{ "id": "diag:load", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 1000,
          "settings": { "checkpointInterval": 1 }
        }
        """;

    [Test]
    public void AdvanceTick_AfterWarmUp_AllocatesNothingOnTheThreadThatRunsTheTick()
    {
        using var runs = RunsFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var scenario = ScenarioFile.ReadFrom(scenarios.Write(DiagLoadHashedEveryTick));
        // The one thread that calls it: no system of the load splits its work, and a pool of the machine's
        // cores would have the measurement contending for threads nothing uses.
        using var jobs = new JobScheduler(threadCount: 1);
        using var run = ScenarioRun.Start(
            scenario, ModuleCatalog.OfTheEngine.Build(scenario), RunFolder.New(runs.Path, TimeProvider.System),
            TimeProvider.System, jobs, writesTrace: false);

        var bytes = Allocation.Measure(warmUpRuns: 100, measuredRuns: 400, _ => run.AdvanceTick());

        run.Finish();
        Assert.That(bytes, Is.Zero);
    }
}
