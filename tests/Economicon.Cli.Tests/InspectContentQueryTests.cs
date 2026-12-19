// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// Defs and the ID table of a world built from packs, read through the state queries every other reader of
/// this engine's state uses (goal.md, "Defs and the ID table through state queries"): the running world
/// answers through the control API, and the snapshot that world wrote answers the same bytes once
/// <c>econ inspect</c> is told which packs the world was built from, because a snapshot holds state and not
/// the content its dense IDs stand for.
/// </summary>
public class InspectContentQueryTests
{
    private const int Ok = 0;

    // The snapshot's state needs content the world reading it has not, which is what a world built from no
    // pack is to a snapshot of a world over a pack: the same code econ run gives a save it cannot load.
    private const int SaveContentMissing = 3;

    // The packs named on the command line do not load, which is the same answer econ content validate gives.
    private const int ContentFaults = 1;

    // Nothing here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    private const int FewTicks = 2;

    // The def of the sample base pack whose fields these tests read: it holds one of every kind of field a
    // def can hold, including a reference to another def of the pack and a record nested inside it.
    private const string TheThing = "def/sample:thing-002";

    private const string TheIdTable = "ids";

    // Every field the thing holds, nested record and all, which is what the def answer counts.
    private const int FieldsOfTheThing = 9;

    // A manifest that stops in the middle of its first and only line: the fault of reading it names the pack
    // and pack.json inside it.
    private const string TheManifestThatStops = """{ "id": "broken", """;

    // Room for every store of the world and every def of the pack on one page, so the table is read whole.
    private const string TheWholeTable = "100";

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Inspect_OfADefOfTheWorldsPacks_PrintsEveryFieldOfItWithItsSlot()
    {
        var path = TheSnapshotOfAWorldOfTheSamplePack();

        var inspected = TheBinary(TheInspectionOf(path, TheThing), out var printed, out var refused);

        Assert.That(inspected, Is.EqualTo(Ok), refused);
        Golden.Verify(printed, "InspectDefJson");
    }

    [Test]
    public void Inspect_OfTheIdTableOfTheWorldsPacks_NamesEveryStoreAndEveryDefByPackName()
    {
        var path = TheSnapshotOfAWorldOfTheSamplePack();

        var inspected = TheBinary(
            [.. TheInspectionOf(path, TheIdTable), "--limit", TheWholeTable], out var printed, out var refused);

        Assert.That(inspected, Is.EqualTo(Ok), refused);
        Golden.Verify(printed, "InspectIdsJson");
    }

    [Test]
    public void Inspect_OfADefAndTheIdTableOfASnapshot_PrintsWhatTheRunningWorldAnswered()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheShelfScenario));

        var ran = TheBinary(TheRunTo(FewTicks), out _, out var failed);
        var queriedTheDef = TheBinary(TheQueryOf(TheThing), out var liveDef, out var refusedTheDef);
        var queriedTheTable = TheBinary(
            [.. TheQueryOf(TheIdTable), "--limit", TheWholeTable], out var liveTable, out var refusedTheTable);
        var taken = TheBinary(["call", "world:snapshot", "--runs", _runs.Path], out var written, out var notTaken);
        var exitCode = StopAndWaitFor(serving);

        var path = TheResultIn(written).GetProperty("path").GetString()!;
        var inspectedTheDef = TheBinary(TheInspectionOf(path, TheThing), out var savedDef, out var unreadable);
        var inspectedTheTable = TheBinary(
            [.. TheInspectionOf(path, TheIdTable), "--limit", TheWholeTable], out var savedTable, out var unread);
        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo(Ok), failed);
            Assert.That((queriedTheDef, queriedTheTable), Is.EqualTo((Ok, Ok)), refusedTheDef + refusedTheTable);
            Assert.That(taken, Is.EqualTo(Ok), notTaken);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(inspectedTheDef, Is.EqualTo(Ok), unreadable);
            Assert.That(inspectedTheTable, Is.EqualTo(Ok), unread);
            Assert.That(savedDef, Is.EqualTo(TheStateIn(liveDef).GetRawText() + "\n"));
            Assert.That(savedTable, Is.EqualTo(TheStateIn(liveTable).GetRawText() + "\n"));
        });
    }

    [Test]
    public void Query_OfADefOfTheRunningWorld_AnswersItsFieldsThroughTheControlApi()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheShelfScenario));

        var queried = TheBinary(TheQueryOf(TheThing), out var live, out var refused);
        var exitCode = StopAndWaitFor(serving);

        var state = TheStateIn(live);
        Assert.Multiple(() =>
        {
            Assert.That(queried, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(state.GetProperty("def").GetString(), Is.EqualTo("sample:thing-002"));
            Assert.That(state.GetProperty("total").GetInt32(), Is.EqualTo(FieldsOfTheThing));
            Assert.That(TheFieldAt(state, 0).GetProperty("path").GetString(), Is.EqualTo("count"));
            Assert.That(TheFieldAt(state, 0).GetProperty("value").GetString(), Is.EqualTo("2"));
            Assert.That(TheFieldAt(state, 4).GetProperty("kind").GetString(), Is.EqualTo("reference"));
            Assert.That(TheFieldAt(state, 4).GetProperty("value").GetString(), Is.EqualTo("sample:thing-001"));
        });
    }

    // A command line that names no pack reads the snapshot into a world with no content, and the snapshot's
    // state refers to the pack's content: that is every pack it was made with gone, so the read is refused
    // the way any load missing content is, naming the pack and the content to pass. The bug this catches is
    // a read that goes through because the world holds no content and answers from the saved numbers, which
    // name content of whatever pack is loaded next time instead.
    [Test]
    public void Inspect_OfADefWithNoPackNamed_SaysWhichContentTheSnapshotNeeds()
    {
        var path = TheSnapshotOfAWorldOfTheSamplePack();

        var inspected = TheBinary(["inspect", path, TheThing, "--json"], out var printed, out var refused);

        Assert.Multiple(() =>
        {
            Assert.That(inspected, Is.EqualTo(SaveContentMissing));
            Assert.That(refused, Does.Contain("sample").And.Contain("sample:thing-001"));
            Assert.That(printed, Is.Empty);
        });
    }

    [Test]
    public void Inspect_WithAPackThatDoesNotLoad_NamesTheFault_AndPrintsNoAnswer()
    {
        var path = TheSnapshotOfAWorldOfTheSamplePack();
        using var packs = PackFolder.Create();
        var broken = packs.Pack("broken", TheManifestThatStops);

        var inspected = TheBinary(
            ["inspect", path, TheThing, "--json", "--pack", broken], out var printed, out var refused);

        Assert.Multiple(() =>
        {
            Assert.That(inspected, Is.EqualTo(ContentFaults));
            Assert.That(refused, Does.Contain("broken").And.Contain("pack.json"));
            Assert.That(printed, Is.Empty);
        });
    }

    // A snapshot of a world the sample pack's defs were loaded into, taken through the control API, so what
    // econ inspect reads is a file a served run wrote and not one a test built by hand.
    private string TheSnapshotOfAWorldOfTheSamplePack()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheShelfScenario));

        var ran = TheBinary(TheRunTo(FewTicks), out _, out var failed);
        var taken = TheBinary(["call", "world:snapshot", "--runs", _runs.Path], out var written, out var notTaken);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo(Ok), failed);
            Assert.That(taken, Is.EqualTo(Ok), notTaken);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
        });

        return TheResultIn(written).GetProperty("path").GetString()!;
    }

    private static string[] TheInspectionOf(string path, string query) =>
        ["inspect", path, query, "--json", "--pack", BasePack.Folder];

    private static JsonElement TheFieldAt(JsonElement state, int at) => state.GetProperty("fields")[at];

    private static JsonElement TheStateIn(string response) => TheResultIn(response).GetProperty("state");

    private static JsonElement TheResultIn(string response)
    {
        using var answer = JsonDocument.Parse(response);
        return answer.RootElement.GetProperty("result").Clone();
    }

    private string[] TheQueryOf(string query) => ["call", "world:query", "--query", query, "--runs", _runs.Path];

    private string[] TheRunTo(int tick) =>
        ["call", "world:run-to", "--tick", tick.ToString(CultureInfo.InvariantCulture), "--runs", _runs.Path];

    private int StopAndWaitFor(Serving serving)
    {
        var stopped = TheBinary(["call", "host:stop", "--runs", _runs.Path], out _, out var error);
        Assert.That(stopped, Is.EqualTo(Ok), error);
        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread], _runs, new FakeClock(Now), TheModules);

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems, new FakeClock(Now), TheModules);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    // The sample pack's module and the shelf module that reads its defs, as a scenario of a mod's packs names
    // the modules those packs belong to.
    private static ModuleCatalog TheModules =>
        new(() => new SampleModule(), () => new ShelfModule(), () => new EngineDefsModule());

    private static string TheShelfScenario =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:content-queries",
          "packs": ["{{BasePack.Folder.Replace('\\', '/')}}"],
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
            { "id": "shelf:mod", "version": "1.0.0" },
            { "id": "engine:defs", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": 10,
          "assertions": []
        }
        """;
}
