// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a serve does with an edit to a pack its scenario named: it reads the content again in the background,
/// stages it and swaps it into the world at the start of a tick, so the world a client is querying answers the
/// edited number without the serve being restarted (goal.md, "Reach it through the control API").
/// </summary>
public class ServedReloadTests
{
    private const int Ok = 0;

    private const int EngineError = 3;

    // Nothing here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    // The shelf column the module fills from the database the world is running on that tick, which is the one
    // a reload swaps; the column before it keeps the number the world started on.
    private const string TheReloadedCount = ShelfModule.Stock + "/0/3";
    private const string TheCountItStartedOn = ShelfModule.Stock + "/0/1";

    private const long CountTheModWrites = 4;
    private const long CountTheEditWrites = 7;

    // The pack the tests edit, as its manifest names it and where its one def file sits in it.
    private const string TheModsPackId = "shelf.mod";
    private const string TheChangesFile = "defs/changes.json";

    // The def an edit brings in that a running world has no room for.
    private const string TheAddedDef = "shelf.mod:thing-new";

    // How a reload shows up in the run's log: the category its lines carry.
    private const string TheReloadCategory = "\"category\":\"reload\"";

    // An edit caught half-written, which is what a file watch sees while an editor is saving: it is read,
    // it does not load, and the world has to keep what it had.
    private const string TheHalfWrittenPatch = """
        [
          {
            "type": "sample:thing",
            "id":
        """;

    // An edit that loads and that a running world still cannot take: a def ID nothing in the world's state
    // can name, because the world was built without it.
    private static string ThePatchAddingADef =>
        $$"""
        [
          {
            "type": "sample:thing",
            "id": "{{TheAddedDef}}",
            "add": {
              "count": 3,
              "rate": 1.0,
              "enabled": true,
              "label": "a def an edit brings in",
              "needs": "{{ShelfModule.Thing}}",
              "steps": [],
              "measure": { "weight": 0.5, "limit": 2 }
            }
          }
        ]
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    // A reload has to be noticed, read in the background and then swapped in at a tick: longer than the quiet
    // window a watch settles a burst of file-system events over, and nothing waits for it unless it never comes.
    private static readonly TimeSpan ReloadPatience = TimeSpan.FromSeconds(20);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // The first of the goal's reaches: an edit to a pack the scenario named reaches the world the serve is
    // holding, and the existing state query is what answers the new number.
    [Test]
    public void Serve_APackItWatchesIsEdited_AnswersTheNewValueWithoutARestart()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var mod = TheModPatchingTheCount(packs, CountTheModWrites);
        using var serving = StartServing(scenarios.Write(TheShelfWorld(mod)));
        var before = TheNumberAnsweredFor(TheReloadedCount);

        TheCountPatchedTo(mod, CountTheEditWrites);
        var after = TheReloadedCountOnceItIs(CountTheEditWrites);
        var startedOn = TheNumberAnsweredFor(TheCountItStartedOn);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(before, Is.EqualTo(CountTheModWrites), "the world did not start on the mod's number");
            Assert.That(after, Is.EqualTo(CountTheEditWrites), "the edit never reached the served world");
            Assert.That(
                startedOn,
                Is.EqualTo(CountTheModWrites),
                "a reload must not change what a system resolved before the world ran");
        });
    }

    // The second of the goal's reaches: whatever became of an edit, this run says so. A reload the world took
    // carries the tick it landed on and the fingerprint of the content now in use, and has nothing to explain.
    [Test]
    public void Reloads_AnEditThatLands_CarriesItsTickItsResultAndTheNewFingerprint()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var mod = TheModPatchingTheCount(packs, CountTheModWrites);
        using var serving = StartServing(scenarios.Write(TheShelfWorld(mod)));

        TheCountPatchedTo(mod, CountTheEditWrites);
        var reload = TheFirstReloadReported();
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(reload.GetProperty("result").GetString(), Is.EqualTo("applied"));
            Assert.That(reload.GetProperty("number").GetInt32(), Is.EqualTo(1));
            Assert.That(reload.GetProperty("tick").GetInt64(), Is.GreaterThan(0));
            Assert.That(
                reload.GetProperty("fingerprint").GetString(),
                Has.Length.EqualTo(ReportJson.HexDigitsOfAHash),
                "an applied reload names the content the world is now running on");
            Assert.That(reload.GetProperty("reason").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(reload.GetProperty("errors").GetArrayLength(), Is.Zero);
            Assert.That(reload.GetProperty("refusals").GetArrayLength(), Is.Zero);
        });
    }

    // An edit that does not load at all: the serve keeps running on the content it had, and the report says
    // so and names the pack, the file and the line of the fault, which is what a modder has to fix.
    [Test]
    public void Reloads_AnEditThatDoesNotLoad_SaysWhereTheFaultIsAndThatTheOldContentStays()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var mod = TheModPatchingTheCount(packs, CountTheModWrites);
        using var serving = StartServing(scenarios.Write(TheShelfWorld(mod)));

        TheChangesWritten(mod, TheHalfWrittenPatch);
        var reload = TheFirstReloadReported();
        var stillRunningOn = TheNumberAnsweredFor(TheReloadedCount);
        var exitCode = StopAndWaitFor(serving);

        var fault = reload.GetProperty("errors")[0];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(reload.GetProperty("result").GetString(), Is.EqualTo("failed"));
            Assert.That(
                reload.GetProperty("reason").GetString(),
                Does.Contain("still running on the content it had"));
            Assert.That(reload.GetProperty("errors").GetArrayLength(), Is.GreaterThan(0), reload.ToString());
            Assert.That(fault.GetProperty("pack").GetString(), Is.EqualTo(TheModsPackId));
            Assert.That(fault.GetProperty("path").GetString(), Does.Contain(TheChangesFile));
            Assert.That(fault.GetProperty("line").GetInt32(), Is.GreaterThan(0));
            Assert.That(
                stillRunningOn,
                Is.EqualTo(CountTheModWrites),
                "a reload that did not load must leave the world on the content it had");
        });
    }

    // An edit the engine's own limits will not have: it loads, and a running world still cannot take it,
    // because a def ID that was not there when the world started is one nothing in it can refer to.
    [Test]
    public void Reloads_AnEditThatAddsADefId_IsRefusedSayingWhatTheLimitWas()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var mod = TheModPatchingTheCount(packs, CountTheModWrites);
        using var serving = StartServing(scenarios.Write(TheShelfWorld(mod)));

        TheChangesWritten(mod, ThePatchAddingADef);
        var reload = TheFirstReloadReported();
        var stillRunningOn = TheNumberAnsweredFor(TheReloadedCount);
        var exitCode = StopAndWaitFor(serving);

        var refusal = reload.GetProperty("refusals")[0];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(reload.GetProperty("result").GetString(), Is.EqualTo("refused"), reload.ToString());
            Assert.That(
                reload.GetProperty("reason").GetString(),
                Does.Contain("still running on the content it had"));
            Assert.That(refusal.GetProperty("reason").GetString(), Is.EqualTo(ContentReloads.DefsAdded));
            Assert.That(refusal.GetProperty("ids")[0].GetString(), Is.EqualTo(TheAddedDef));
            Assert.That(
                stillRunningOn,
                Is.EqualTo(CountTheModWrites),
                "a refused reload must leave the world on the content it had");
        });
    }

    // The last of the goal's reaches: whatever became of an edit, the run's log holds a line for it with the
    // same fields the report carries, so a reload can be followed afterwards in the log the run leaves behind.
    [Test]
    public void Reloads_WhateverBecameOfThem_AreEachWrittenToTheRunLog()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var mod = TheModPatchingTheCount(packs, CountTheModWrites);
        using var serving = StartServing(scenarios.Write(TheShelfWorld(mod)));

        TheChangesWritten(mod, TheHalfWrittenPatch);
        _ = TheFirstReloadReported();
        TheCountPatchedTo(mod, CountTheEditWrites);
        var reported = TheReloadsReportedOnceThereAre(2);
        var exitCode = StopAndWaitFor(serving);

        var logged = TheReloadLines();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(reported, Is.EqualTo(2), "both edits must have settled before the log is read");
            Assert.That(logged, Has.Length.EqualTo(2), string.Join("\n", logged));
            Assert.That(
                logged[0],
                Does.Contain("Reload 1 failed").And.Contain("content none").And.Contain("fault(s)")
                    .And.Contain("refusal(s)").And.Contain("still running on the content it had"));
            Assert.That(
                logged[1],
                Does.Contain("Reload 2 applied").And.Contain("0 fault(s)").And.Contain("0 refusal(s)")
                    .And.Contain("running on the new content"));
        });
    }

    // Bounded like every other list this host answers: a limit outside what it reads at once is refused with
    // the range, and the serve goes on answering.
    [Test]
    public void Reloads_ALimitOutsideWhatTheHostAnswers_IsRefusedWithItsRange()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var mod = TheModPatchingTheCount(packs, CountTheModWrites);
        using var serving = StartServing(scenarios.Write(TheShelfWorld(mod)));

        var read = TheBinary(
            ["call", "world:reloads", "--limit", "0", "--runs", _runs.Path], out _, out var refused);
        var stillThere = TheBinary(["call", "world:tick", "--runs", _runs.Path], out _, out var unread);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.EqualTo(EngineError), refused);
            Assert.That(refused, Does.Contain("0").And.Contain("1 to"));
            Assert.That(stillThere, Is.EqualTo(Ok), unread);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
        });
    }

    // A pack of its own so the test can rewrite it: the sample base pack lives in the checkout, and a test
    // never writes there.
    private static string TheModPatchingTheCount(PackFolder packs, long count)
    {
        var mod = packs.Pack(
            "shelfmod",
            PackFolder.Manifest("shelf.mod", dependencies: "sample"),
            ("defs/changes.json", TheCountPatch(count)));
        return mod;
    }

    private static void TheCountPatchedTo(string mod, long count) =>
        TheChangesWritten(mod, TheCountPatch(count));

    private static void TheChangesWritten(string mod, string text) => File.WriteAllText(
        Path.Combine(mod, TheChangesFile),
        text,
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    private static string TheCountPatch(long count) =>
        FormattableString.Invariant($$"""
            [
              {
                "type": "sample:thing",
                "id": "{{ShelfModule.Thing}}",
                "patch": { "count": {{count}} }
              }
            ]
            """);

    private static string TheShelfWorld(string mod) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:served-reload",
          "packs": [{{Named(BasePack.Folder)}}, {{Named(mod)}}],
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
            { "id": "shelf:mod", "version": "1.0.0" },
            { "id": "engine:defs", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": 2,
          "assertions": []
        }
        """;

    private static string Named(string pack) =>
        FormattableString.Invariant($"\"{pack.Replace('\\', '/')}\"");

    // A reload lands at the start of a tick, so the world has to be run on for one to show: each turn steps it
    // once and reads the shelf, until the edited number is there or the patience runs out.
    private long TheReloadedCountOnceItIs(long wanted)
    {
        var answered = 0L;
        _ = SpinWait.SpinUntil(
            () => (answered = TheNumberAnsweredFor(TheReloadedCount)) == wanted, ReloadPatience);
        return answered;
    }

    // A reload is noticed, read in the background and settled on a tick, so the world has to be run on for
    // one to be reported: each turn steps it once and reads the report, until a reload is there or the
    // patience runs out.
    private JsonElement TheFirstReloadReported()
    {
        var reported = default(JsonElement);
        _ = SpinWait.SpinUntil(() => TheReloadsReported(out reported) > 0, ReloadPatience);
        Assert.That(reported.ValueKind, Is.EqualTo(JsonValueKind.Object), "no reload was ever reported");
        return reported;
    }

    // The same wait, for a run that has had more than one edit: a later one cannot be read until the one
    // before it has settled, or the two would race for the same page.
    private long TheReloadsReportedOnceThereAre(long wanted)
    {
        var reported = 0L;
        _ = SpinWait.SpinUntil(() => (reported = TheReloadsReported(out _)) >= wanted, ReloadPatience);
        return reported;
    }

    // What the run wrote about its reloads, in the order it wrote them, as the messages a reader of the log
    // sees: the fields of a reload are the holes of its line.
    private string[] TheReloadLines() =>
    [
        .. File.ReadAllLines(Path.Combine(_runs.Runs()[0], "log.jsonl"))
            .Where(line => line.Contains(TheReloadCategory, StringComparison.Ordinal))
            .Select(line => JsonDocument.Parse(line).RootElement.GetProperty("message").GetString()!),
    ];

    private long TheReloadsReported(out JsonElement first)
    {
        StepIt();
        var page = ThePageOfReloads();
        var total = page.GetProperty("total").GetInt64();
        first = total > 0 ? page.GetProperty("reloads")[0] : default;
        return total;
    }

    private JsonElement ThePageOfReloads()
    {
        var read = TheBinary(["call", "world:reloads", "--runs", _runs.Path], out var answered, out var unread);
        Assert.That(read, Is.EqualTo(Ok), unread);

        using var page = JsonDocument.Parse(answered);
        return page.RootElement.GetProperty("result").Clone();
    }

    private void StepIt()
    {
        var stepped = TheBinary(["call", "world:step", "--runs", _runs.Path], out _, out var refusedTheStep);
        Assert.That(stepped, Is.EqualTo(Ok), refusedTheStep);
    }

    private long TheNumberAnsweredFor(string query)
    {
        StepIt();

        var queried = TheBinary(
            ["call", "world:query", "--query", query, "--runs", _runs.Path], out var answer, out var refused);
        Assert.That(queried, Is.EqualTo(Ok), refused);

        using var answered = JsonDocument.Parse(answer);
        return answered.RootElement.GetProperty("result").GetProperty("state").GetProperty("value").GetInt64();
    }

    private int StopAndWaitFor(Serving serving)
    {
        var stopped = TheBinary(["call", "host:stop", "--runs", _runs.Path], out _, out var error);
        Assert.That(stopped, Is.EqualTo(Ok), error);
        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread], _runs, new FakeClock(Now), TheMods);

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems, new FakeClock(Now), TheMods);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private static ModuleCatalog TheMods =>
        new(() => new SampleModule(), () => new ShelfModule(), () => new EngineDefsModule());
}
