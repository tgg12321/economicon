// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What hosting a world for control clients adds to a tick while no client is connected: nothing. The serve
/// is open - the connection file written, the thread that accepts clients running - and the run's ticks are
/// advanced as a step request advances them, so a byte allocated here is a byte every tick of every served
/// world pays for the listener being there (goal.md, <c>Performance</c>).
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class ServedAllocationTests
{
    // Every tick a checkpoint, which is the most a run can ask of itself: the hash of the world's state is
    // taken and one trail entry is written into the report on every single tick (RunAllocationTests).
    private const string DiagLoadHashedEveryTick = """
        {
          "formatVersion": 2,
          "name": "test:diag-load-served",
          "modules": [{ "id": "diag:load", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 1000,
          "settings": { "checkpointInterval": 1 }
        }
        """;

    [Test]
    public void AdvanceTick_WhileTheWorldIsServedToNobody_AllocatesNothingOnTheThreadThatRunsTheTick()
    {
        using var runs = RunsFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var scenario = ScenarioFile.ReadFrom(scenarios.Write(DiagLoadHashedEveryTick));
        // The one thread that calls it: no system of the load splits its work, and a pool of the machine's
        // cores would have the measurement contending for threads nothing uses (RunAllocationTests).
        using var jobs = new JobScheduler(threadCount: 1);
        using var error = new StringWriter();
        using var run = ScenarioRun.Start(
            scenario, ModuleCatalog.OfTheEngine.Build(scenario), RunFolder.New(runs.Path, TimeProvider.System),
            TimeProvider.System, jobs, writesTrace: false, capturesHitches: false);
        using var served = new ServedWorld(run, error);
        var listening = served.OpenTheServe();

        var bytes = Allocation.Measure(warmUpRuns: 100, measuredRuns: 400, _ => run.AdvanceTick());

        var clients = served.ClientCount;
        served.EndTheServe(listening);
        run.Finish();
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);

            // Nothing connected while the ticks ran, so the zero above is the cost of an idle serve and not
            // of a serve nobody had opened.
            Assert.That(clients, Is.Zero);
            Assert.That(served.Failed, Is.Null);
            Assert.That(error.ToString(), Is.Empty);
        });
    }
}
