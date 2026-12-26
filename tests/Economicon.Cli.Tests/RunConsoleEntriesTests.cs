// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core.Jobs;
using Economicon.Session;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The one list of what may be run against a run of this binary's world, run from both sides: a typed line
/// into the in-game console and a request from a control client reach the same entry and get the same answer,
/// whether the entry is a method of the engine's control API or a console command a mod's module registered
/// (work/m5-devtools-console/goal.md, <i>One registry</i>). The stand-in mod's command is in it through its
/// module alone: no file of the engine names the mod.
/// </summary>
public class RunConsoleEntriesTests
{
    private const string TheLaneTheModFills = "0";

    private static readonly string[] TheModsOwnNames = [DispatchModule.Crates.ToString()];

    // The entries that put a command into the world, which is the whole of what changes one: a console over a
    // run that takes no command refuses these and runs everything else
    // (work/m5-replay-scrubber/plan.json, T6).
    private static readonly string[] TheNamesThatChangeTheWorld =
        ["world:set-tunable", "world:submit-command"];

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Entries_OfAServedWorldOfTheStandInMod_HoldTheControlApiMethodsAndTheModsOwnCommand()
    {
        using var scenarios = ScenarioFolder.Create();
        using var jobs = new JobScheduler(threadCount: 1);
        using var error = new StringWriter();
        using var run = TheModsRun(scenarios, jobs);
        using var served = new ServedWorld(run, error);

        var names = served.Registry.Entries.Select(entry => entry.Name).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(names, Is.SupersetOf(ServedMethods.NamesAServedWorldAnswers));
            Assert.That(names, Is.SupersetOf(TheModsOwnNames));
            Assert.That(names, Is.Ordered.Using<string>(StringComparer.Ordinal));
        });
        run.Finish();
    }

    /// <summary>
    /// Which entries change the world and which only read it, as the registry declares it: a console over a
    /// playback of a recording refuses a line that would change the world and runs every line that reads,
    /// and it can only tell them apart by what each entry says of itself
    /// (work/m5-replay-scrubber/goal.md, <i>Done when</i>). A mod's own console command is among those that
    /// read: it runs between two ticks and the world refuses a store it writes.
    /// </summary>
    [Test]
    public void Entries_OfAServedWorldOfTheStandInMod_DeclareTheTwoThatPutACommandIntoTheWorld()
    {
        using var scenarios = ScenarioFolder.Create();
        using var jobs = new JobScheduler(threadCount: 1);
        using var error = new StringWriter();
        using var run = TheModsRun(scenarios, jobs);
        using var served = new ServedWorld(run, error);

        var changing = served.Registry.Entries
            .Where(entry => entry.ChangesTheWorld)
            .Select(entry => entry.Name)
            .ToArray();

        Assert.That(changing, Is.EqualTo(TheNamesThatChangeTheWorld));
        run.Finish();
    }

    /// <summary>
    /// The mod's command is listed as the mod declared it, so a console and a control client tell a developer
    /// what it does and what it takes without the engine knowing anything about it.
    /// </summary>
    [Test]
    public void Entries_OfTheStandInModsConsoleCommand_HoldTheMeaningAndArgumentsItsModuleRegistered()
    {
        using var scenarios = ScenarioFolder.Create();
        using var jobs = new JobScheduler(threadCount: 1);
        using var error = new StringWriter();
        using var run = TheModsRun(scenarios, jobs);
        using var served = new ServedWorld(run, error);

        var crates = served.Registry.Entries.Single(
            entry => string.Equals(entry.Name, DispatchModule.Crates.ToString(), StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(crates.Means, Is.EqualTo(DispatchModule.CratesMeans));
            Assert.That(crates.Takes, Is.EqualTo(new[] { DispatchModule.Lane }));
        });
        run.Finish();
    }

    /// <summary>
    /// One run, one registry, two front ends: a typed line and a control request run the mod's own console
    /// command and a method of the engine's control API, and each pair of answers is the same text. The
    /// console runs on this thread while the serve waits for its next request, so the two never reach the
    /// world at once.
    /// </summary>
    [Test]
    public void RunningAnEntryFromTheConsoleAndFromTheControlApi_AnswersTheSameForAMethodAndForAModsCommand()
    {
        using var scenarios = ScenarioFolder.Create();
        using var jobs = new JobScheduler(threadCount: 1);
        using var error = new StringWriter();
        using var run = TheModsRun(scenarios, jobs);
        using var served = new ServedWorld(run, error);
        using var console = new DeveloperConsole(served.Registry);
        var serve = ServeThread.For(served.Serve);
        serve.Start();

        // A client by itself waits only a moment for the serve to publish where it is, and a full gate beside
        // other builds took longer than that over it.
        Assert.That(
            SpinWait.SpinUntil(() => ConnectionFile.ReadFrom(run.Folder.Path) is not null, Serving.Patience),
            Is.True,
            "the serve published its connection file");

        string crates;
        string hash;
        using (var client = ControlCaller.ConnectTo(run.Folder.Path))
        {
            crates = TheResultIn(client.Call(
                DispatchModule.Crates.ToString(), arguments: $$"""{"lane":{{TheLaneTheModFills}}}"""));
            hash = TheResultIn(client.Call("world:state-hash", id: 2));
            _ = client.Call("host:stop", id: 3);
        }

        Assert.That(serve.Join(Serving.Patience), Is.True, error.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(
                TheAnswerTo(console, $"{DispatchModule.Crates} {TheLaneTheModFills}"),
                Is.EqualTo(crates),
                "the mod's own console command");
            Assert.That(TheAnswerTo(console, "world:state-hash"), Is.EqualTo(hash), "a control API method");
        });
        run.Finish();
    }

    // A run of the stand-in mod's dispatch desk alone, which is where the mod's console command, its tunable
    // and its command type are. It is left sitting at tick 0: the lanes the command answers for are read, not
    // run up, so no tick has to pass for the two sides to be compared.
    private ScenarioRun TheModsRun(ScenarioFolder scenarios, JobScheduler jobs) =>
        ScenarioRun.Start(
            ScenarioFile.ReadFrom(scenarios.Write(TheModsWorld)),
            new ModuleCatalog(() => new DispatchModule()),
            RunFolder.New(_runs.Path, TimeProvider.System),
            TimeProvider.System,
            jobs,
            writesTrace: false,
            capturesHitches: false);

    private static string TheAnswerTo(DeveloperConsole console, string line)
    {
        Assert.That(console.Run(line), Is.True, console.RefusedBecause);
        return Encoding.UTF8.GetString(console.Answer);
    }

    private static string TheResultIn(string response)
    {
        using var answer = JsonDocument.Parse(response);
        return answer.RootElement.GetProperty("result").GetRawText();
    }

    private const string TheModsWorld = """
        {
          "formatVersion": 2,
          "name": "testmod:console-entries",
          "modules": [
            { "id": "testmod:dispatch-desk", "version": "1.0.0" }
          ],
          "seed": 11,
          "ticks": 1,
          "settings": { "checkpointInterval": 1000, "maximumEntities": 16 },
          "assertions": []
        }
        """;
}
