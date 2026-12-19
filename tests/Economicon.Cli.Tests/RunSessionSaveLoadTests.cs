// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

public class RunSessionSaveLoadTests
{
    private const string Scenario = """
        {
          "formatVersion": 2,
          "name": "test:session-save",
          "modules": [{ "id": "engine:turn-order", "version": "1.0.0" }],
          "seed": 1,
          "ticks": 3,
          "commands": [
            { "slot": 0, "afterTick": 1, "type": "engine:turn-order-mark", "payload": "01000000" }
          ]
        }
        """;

    [Test]
    public void Start_WithASavedSession_ExecutesItsFutureOrders()
    {
        using var scenarios = ScenarioFolder.Create();
        var scenario = ScenarioFile.ReadFrom(scenarios.Write(Scenario));
        using var files = PackFolder.Create();
        var save = files.PathOf("session.esav");
        using var source = ScenarioSessionRun.Of(scenario, ModuleCatalog.OfTheEngine, 1, 8);
        source.AdvanceTo(2);
        var state = source.StateToSave();
        Assert.That(state.Session!.CommandCount, Is.GreaterThan(0));
        using (var file = File.Create(save))
        {
            SaveWriter.Write(file, state);
        }

        using var runs = RunsFolder.Create();
        using var jobs = new JobScheduler(threadCount: 1);
        var clock = new FakeClock(SaveRuns.Now);
        using var loaded = ScenarioRun.Start(
            scenario, ModuleCatalog.OfTheEngine, RunFolder.New(runs.Path, clock), clock, jobs,
            writesTrace: false, capturesHitches: false, loadFrom: save);
        source.AdvanceTo(4);
        Assert.That(loaded.AdvanceTick(), Is.True);
        Assert.That(loaded.AdvanceTick(), Is.True);
        Assert.That(loaded.World.StateHashNow(), Is.EqualTo(source.World.StateHashNow()));
    }

    [Test]
    public void Run_WithSave_KeepsTheSessionSequenceNumbers()
    {
        using var scenarios = ScenarioFolder.Create();
        var scenarioPath = scenarios.Write(Scenario);
        var scenario = ScenarioFile.ReadFrom(scenarioPath);
        using var files = PackFolder.Create();
        var save = files.PathOf("session.esav");
        var input = files.PathOf("input.esav");
        using var source = ScenarioSessionRun.Of(scenario, ModuleCatalog.OfTheEngine, 1, 8);
        var state = source.StateToSave();
        var session = new SaveSession([1], []);
        var command = scenario.Commands[0];
        session.Add(new Command(command.Type, 0, targetTick: 1, sequence: 0, command.Payload));
        using (var file = File.Create(input))
        {
            SaveWriter.Write(file, new SaveContents
            {
                Snapshot = state.Snapshot,
                Modules = state.Modules,
                Stores = state.Stores,
                Session = session,
            });
        }

        using var runs = RunsFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var clock = new FakeClock(SaveRuns.Now);
        Assert.That(Program.Run(
            ["run", scenarioPath, "--runs", runs.Path, "--threads", "1", "--load", input, "--save", save],
            output, error, clock, ModuleCatalog.OfTheEngine), Is.Zero, error.ToString());
        using var jobs = new JobScheduler(threadCount: 1);
        using var loaded = ScenarioRun.Start(
            ScenarioFile.ReadFrom(scenarioPath), ModuleCatalog.OfTheEngine, RunFolder.New(runs.Path, clock),
            clock, jobs, writesTrace: false, capturesHitches: false, loadFrom: save);
        Assert.That(loaded.Loaded!.Session, Is.Not.Null);
        Assert.That(loaded.Loaded.Session!.NextSequenceFor(0), Is.EqualTo(2));
    }
}
