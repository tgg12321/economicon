// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The run option that keeps a snapshot: the run writes the world it ended with into its own folder, the
/// report and the JSON answer name the file, and <c>econ inspect</c> answers on what it left (goal.md,
/// Approach 5). The world kept is the one at the end of the run and no earlier tick can be asked for
/// (questions.md, A5), so the option takes no argument.
/// </summary>
public class RunSnapshotTests
{
    private const int Ok = 0;
    private const string TheSnapshot = "world.snapshot";

    // The mod's scenario splits no work, so the run is given the one thread that calls it rather than a pool
    // of the machine's cores (RunCommandTests says why).
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 12, 18, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Run_WithTheSnapshotOption_LeavesASnapshotOfTheWorldInTheRunFolder()
    {
        var exitCode = TheRun(["--snapshot"], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(new FileInfo(ThePathOf(TheSnapshot)).Length, Is.GreaterThan(0));
        });
    }

    [Test]
    public void Run_WithoutTheSnapshotOption_LeavesNoSnapshot_AndTheReportNamesNone()
    {
        TheRun([], out _, out _);

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(ThePathOf(TheSnapshot)), Is.False);
            Assert.That(
                TheReport().GetProperty("run").GetProperty("snapshot").ValueKind,
                Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Run_WithTheSnapshotOption_NamesTheFileItKeptInTheReportAndInTheJsonAnswer()
    {
        TheRun(["--snapshot", "--json"], out var output, out _);

        Assert.Multiple(() =>
        {
            Assert.That(
                TheReport().GetProperty("run").GetProperty("snapshot").GetString(), Is.EqualTo(TheSnapshot));
            Assert.That(TheAnswer(output).GetProperty("snapshot").GetString(), Is.EqualTo(TheSnapshot));
        });
    }

    [Test]
    public void Run_WithTheSnapshotOption_TellsAPersonWhereTheSnapshotWent()
    {
        TheRun(["--snapshot"], out var output, out _);

        Assert.That(output, Does.Contain(TheSnapshot));
    }

    // The point of keeping one: a later command answers queries on the world the run ended with, without the
    // run having to be played again (.claude/rules/visibility.md).
    [Test]
    public void Inspect_WithTheSnapshotARunKept_ExitsZero_AndNamesTheRunsStores()
    {
        TheRun(["--snapshot"], out _, out _);

        using var output = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(["inspect", ThePathOf(TheSnapshot)], output, problems);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, problems.ToString()), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output.ToString(), Does.Contain(StockroomModule.Stock.ToString()));
        });
    }

    [Test]
    public void Inspect_WithTheSnapshotARunKept_AnswersAQueryOnTheStateTheRunEndedWith()
    {
        TheRun(["--snapshot"], out _, out _);

        using var output = new StringWriter();
        using var problems = new StringWriter();
        // The query needs the module whose store it names, as econ inspect does on any snapshot a mod's
        // world left (progress.md, T6).
        var exitCode = Program.Run(
            ["inspect", ThePathOf(TheSnapshot), $"{StockroomModule.Stock}/0/0"], output, problems,
            new FakeClock(Now), TheMod);

        // Four deliveries over the scenario's ten ticks, one crate each onto the first shelf.
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, problems.ToString()), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output.ToString(), Does.Contain("4"));
        });
    }

    // The mod's module alone, as a host hands a mod's module in until the mod loader exists (M6).
    private static ModuleCatalog TheMod => new(() => new StockroomModule());

    private static string TheScenarioTheModShips =>
        Path.Combine(AppContext.BaseDirectory, "testmod", "scenarios", "stockroom.json");

    private static JsonElement TheAnswer(string output) => JsonDocument.Parse(output).RootElement;

    private string ThePathOf(string file) => Path.Combine(_runs.Runs()[0], file);

    private JsonElement TheReport() =>
        JsonDocument.Parse(File.ReadAllBytes(ThePathOf("report.json"))).RootElement;

    private int TheRun(string[] asked, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        string[] always = ["run", TheScenarioTheModShips, "--runs", _runs.Path, "--threads", OneThread];
        var exitCode = Program.Run([.. always, .. asked], written, problems, new FakeClock(Now), TheMod);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
