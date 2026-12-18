// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A run whose pack divides by zero on every row keeps ticking: the run passes, every tick is run, and the
/// rules that failed come back in the run's own report, bounded as its other reports are and naming the
/// tick, system, pack, file and line of each. Played as two peers of one game, the same failure happens the
/// same way on both: their checkpoints agree and each reports it identically.
/// </summary>
public class RunRuleFailureTests
{
    private const int Ok = 0;

    private const string PackId = "spoilage";

    private const string DefsFile = "defs/spoiling.json";

    /// <summary>The line the failing effect is written on, which the report names.</summary>
    private const int FailingLine = 6;

    /// <summary>How many ticks the scenario runs, each abandoning every row.</summary>
    private const int Ticks = 3;

    /// <summary>
    /// The rows, and the failing effects, of the overflowing pack: one effect fails on each row, so the run
    /// meets this many distinct failures a tick - comfortably more than a world has room to hold.
    /// </summary>
    private const int Overflowing = 80;

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    private ScenarioFolder _scenarios = null!;

    private static ModuleCatalog TheModules =>
        new(() => new SpoilageModule(), () => new EngineDefsModule());

    private static ModuleCatalog TheOverflowingModules =>
        new(() => new SpoilageModule(Overflowing), () => new EngineDefsModule());

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _runs.Dispose();
        _scenarios.Dispose();
    }

    [Test]
    public void Run_AScenarioWhoseEffectDividesByZero_RunsEveryTickAndPasses()
    {
        using var folder = PackFolder.Create();
        var run = Running(folder, "--json");

        using var summary = JsonDocument.Parse(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(summary.RootElement.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(summary.RootElement.GetProperty("ticksRun").GetInt64(), Is.EqualTo(Ticks));
            Assert.That(TheReport().GetProperty("pass").GetBoolean(), Is.True);
        });
    }

    [Test]
    public void Run_AScenarioWhoseEffectDividesByZero_ReportsItWithTickSystemPackFileAndLine()
    {
        using var folder = PackFolder.Create();
        var run = Running(folder);

        var failures = TheReport().GetProperty("ruleFailures");
        var only = failures.GetProperty("failed")[0];
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(failures.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(only.GetProperty("firstTick").GetInt64(), Is.Zero);
            Assert.That(only.GetProperty("latestTick").GetInt64(), Is.EqualTo(Ticks - 1));
            Assert.That(only.GetProperty("system").GetString(), Is.EqualTo(SpoilageModule.SystemId));
            Assert.That(only.GetProperty("kind").GetString(), Is.EqualTo("DivideByZero"));
            Assert.That(only.GetProperty("pack").GetString(), Is.EqualTo(PackId));
            Assert.That(only.GetProperty("file").GetString(), Is.EqualTo(DefsFile));
            Assert.That(only.GetProperty("line").GetInt32(), Is.EqualTo(FailingLine));
        });
    }

    // One entry counts every row it abandoned, however many ticks and rows failed, so a rule that fails on a
    // whole store cannot flood the page.
    [Test]
    public void Run_AnEffectFailingOnEveryRowOfEveryTick_CountsTheRowsAgainstOneEntry()
    {
        using var folder = PackFolder.Create();
        var run = Running(folder);

        var failures = TheReport().GetProperty("ruleFailures");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(failures.GetProperty("failed").GetArrayLength(), Is.EqualTo(1));
            Assert.That(failures.GetProperty("rows").GetInt64(), Is.EqualTo(Ticks * SpoilageModule.Rows));
            Assert.That(failures.GetProperty("failed")[0].GetProperty("rows").GetInt64(),
                Is.EqualTo(Ticks * SpoilageModule.Rows));
            Assert.That(failures.GetProperty("dropped").GetInt64(), Is.Zero);
        });
    }

    // A run that meets more distinct failures than the world holds still reports a bounded total: what it
    // holds, never what it has turned away. The ones it had no room for are counted as they happen, once an
    // evaluation, so over three ticks the same turned-away rule is counted three times (goal.md, Done when -
    // Run-time failures).
    [Test]
    public void Run_AScenarioWithMoreFailingRulesThanTheWorldHolds_CountsWhatItHoldsAsTheTotal()
    {
        using var folder = PackFolder.Create();
        var run = RunningOverflowing(folder);

        var failures = TheReport().GetProperty("ruleFailures");
        var held = failures.GetProperty("limit").GetInt32();
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(failures.GetProperty("failed").GetArrayLength(), Is.EqualTo(held), "failed");
            Assert.That(failures.GetProperty("total").GetInt32(), Is.EqualTo(held), "total");
            Assert.That(
                failures.GetProperty("dropped").GetInt64(),
                Is.EqualTo((Overflowing - held) * (long)Ticks),
                "dropped");
        });
    }

    // What the total no longer says, the printed page says itself, so a reader of the console still learns
    // that failures were turned away.
    [Test]
    public void Run_AScenarioWithMoreFailingRulesThanTheWorldHolds_SaysHowManyItHadNoRoomFor()
    {
        using var folder = PackFolder.Create();
        var run = RunningOverflowing(folder);

        var dropped = TheReport().GetProperty("ruleFailures").GetProperty("dropped").GetInt64();
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(
                run.Output,
                Does.Contain(FormattableString.Invariant($"{dropped} failures had no room to be held.")));
        });
    }

    // The shape the run report and the summary both print, pinned so a change to either is seen.
    [Test]
    public void Run_AScenarioWhoseEffectDividesByZero_PrintsTheFailuresInTheShapeTheGoldenHolds()
    {
        using var folder = PackFolder.Create();
        var run = Running(folder, "--json");

        Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
        using var summary = JsonDocument.Parse(run.Output);
        Golden.Verify(
            // Golden.Verify compares ordinally against a file checked out with LF, so the join is \n, never
            // the machine's own line end.
            summary.RootElement.GetProperty("ruleFailures").GetRawText()
            + "\n"
            + TheReport().GetProperty("ruleFailures").GetRawText(),
            "RunRuleFailuresJson");
    }

    // Every peer of one game works the rule out the same way, so a failure is not a source of drift: the
    // checkpoints of their state agree and both report the same entry (goal.md, Done when - Run-time
    // failures; acceptance 5 of this task).
    [Category("Slow")]
    [Test]
    public void Run_TheSameFailureAsTwoPeers_AgreesOnEveryCheckpointAndReportsItIdentically()
    {
        using var folder = PackFolder.Create();
        var run = Running(folder, "--peers", "2", "--json");

        using var summary = JsonDocument.Parse(run.Output);
        var peers = summary.RootElement.GetProperty("ruleFailures");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Error);
            Assert.That(summary.RootElement.GetProperty("checkpointsCompared").GetInt64(), Is.Positive);
            Assert.That(summary.RootElement.GetProperty("checkpointsAgreed").GetBoolean(), Is.True);
            Assert.That(peers.GetArrayLength(), Is.EqualTo(2));
            Assert.That(peers[0].GetProperty("failures").GetProperty("failed").GetArrayLength(),
                Is.EqualTo(1));
            Assert.That(
                peers[1].GetProperty("failures").GetRawText(),
                Is.EqualTo(peers[0].GetProperty("failures").GetRawText()));
        });
    }

    private JsonElement TheReport() =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_runs.Runs()[0], "report.json"))).RootElement;

    // Two effects on one value: the first sets the stock of every row, the second divides by a stock the
    // first made zero, so every row of every tick is abandoned. The failing effect sits on FailingLine.
    private static string TheSpoilingDef() => $$"""
        {
          "type": "{{SpoilageModule.StockingType}}",
          "id": "{{PackId}}:spoiling-001",
          "effects": [
            { "target": "{{SpoilageModule.Stock}}", "kind": "set", "value": "4" },
            { "target": "{{SpoilageModule.Stock}}", "kind": "add", "value": "100 // ({{SpoilageModule.Stock}} - 4)" }
          ]
        }
        """;

    // One def whose effects each divide by one row's own number, on a line of its own: effect n abandons
    // row n and no other, so the run meets one distinct failure a row.
    private static string TheOverflowingDefs()
    {
        var effects = new StringBuilder();
        for (var row = 0; row < Overflowing; row++)
        {
            effects.Append(row == 0 ? "\n    " : ",\n    ").Append(FormattableString.Invariant(
                $$"""{ "target": "{{SpoilageModule.Stock}}", "kind": "add", "value": "100 // ({{SpoilageModule.Row}} - {{row}})" }"""));
        }

        return $$"""
            [{
              "type": "{{SpoilageModule.StockingType}}",
              "id": "{{PackId}}:overflowing-001",
              "effects": [{{effects}}
              ]
            }]
            """;
    }

    private static string ThePack(PackFolder folder, string defs) =>
        folder.Pack("spoilage", PackFolder.Manifest(PackId), (DefsFile, defs));

    // A pack named in the JSON of a scenario file, where the separators of this machine are not the escape
    // JSON reads a backslash as.
    private static string Named(string pack) =>
        FormattableString.Invariant($"\"{pack.Replace('\\', '/')}\"");

    private static string TheScenarioOver(string pack) => $$"""
        {
          "formatVersion": 3,
          "name": "test:rule-failures",
          "packs": [{{Named(pack)}}],
          "modules": [
            { "id": "spoilage:base", "version": "1.0.0" },
            { "id": "engine:defs", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": {{Ticks}},
          "settings": { "checkpointInterval": 1 }
        }
        """;

    private (int ExitCode, string Output, string Error) Running(PackFolder folder, params string[] options) =>
        Running(folder, "[" + TheSpoilingDef() + "]", TheModules, options);

    private (int ExitCode, string Output, string Error) RunningOverflowing(PackFolder folder) =>
        Running(folder, TheOverflowingDefs(), TheOverflowingModules, []);

    private (int ExitCode, string Output, string Error) Running(
        PackFolder folder, string defs, ModuleCatalog modules, string[] options)
    {
        var path = _scenarios.Write(TheScenarioOver(ThePack(folder, defs)));
        string[] arguments = ["run", path, "--runs", _runs.Path, "--threads", "1", .. options];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error, new FakeClock(Now), modules);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        TestContext.Out.WriteLine(error.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
