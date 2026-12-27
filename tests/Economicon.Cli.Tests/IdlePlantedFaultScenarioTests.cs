// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>planted-faults/idle-planted-fault</c> scenario the engine ships: the one shipped file that asks a
/// game to break a rule of its own on a named tick. A run of it fails at that tick and leaves a failure
/// bundle beside its report, and one <c>econ replay</c> of that bundle meets the same failure again, which is
/// what makes a failure of the idle game worth reporting (design section 9).
/// </summary>
public class IdlePlantedFaultScenarioTests
{
    // The run failed in a tick, which is what a planted fault leaves the shell.
    private const int ScenarioFailed = 1;

    // The tick the file plants the fault on, which is the tick after the command's own.
    private const int TheTickTheFaultIsPlantedOn = 61;

    // The rule the plant breaks, the part of the world it came out of, and the module that registered both.
    private const string TheRule = "idle:prices-in-band";
    private const string TheGame = "idle:game";

    // Hashed every tenth tick, so the run records seven checkpoints before the one that broke.
    private const int TheCheckpointsBeforeTheFault = 7;

    // No thread count reaches a result, so the scenario's own eight are not asked of a test machine.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 26, 20, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    /// <summary>The shipped file, as it is published beside the binary.</summary>
    private static string ScenarioPath =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", "planted-faults", "idle-planted-fault.json");

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    /// <summary>
    /// The run fails on the planted tick and leaves the bundle beside its report, with the report naming
    /// both the file and the rule that broke: what a reader opens the run folder for.
    /// </summary>
    [Test]
    public void Run_OnTheShippedPlantedFaultScenario_FailsOnThePlantedTick_AndLeavesTheBundleItsReportNames()
    {
        var exitCode = RunTheScenario(out var output);

        var report = JsonDocument.Parse(
            File.ReadAllBytes(Path.Combine(_runs.Runs()[0], RunFiles.Report))).RootElement;
        var broken = report.GetProperty("brokenRules")[0];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), output);
            Assert.That(broken.GetProperty("invariant").GetString(), Is.EqualTo(TheRule));
            Assert.That(broken.GetProperty("module").GetString(), Is.EqualTo(TheGame));
            Assert.That(broken.GetProperty("tick").GetInt64(), Is.EqualTo(TheTickTheFaultIsPlantedOn));
            Assert.That(broken.GetProperty("message").GetString(), Does.Contain("idle:plate"));
            Assert.That(report.GetProperty("bundle").GetProperty("file").GetString(), Is.EqualTo("failure.ebun"));
            Assert.That(File.Exists(Path.Combine(_runs.Runs()[0], "failure.ebun")), Is.True);
        });
    }

    /// <summary>
    /// One replay of that bundle meets the same failure again and says so field for field: the rule, the
    /// part of the world it came out of, the module that registered it, the tick, and how much of the run's
    /// hash trail the playback held its own world to.
    /// </summary>
    [Test]
    public void Replay_OfThePlantedFaultsBundle_MeetsTheSameRuleAtTheSameTick_AndSaysWhatItCompared()
    {
        RunTheScenario(out _);

        var exitCode = ReplayTheBundle(out var output);

        var met = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), output);
            Assert.That(met.GetProperty("matched").GetBoolean(), Is.True);
            Assert.That(met.GetProperty("rule").GetString(), Is.EqualTo(TheRule));
            Assert.That(met.GetProperty("source").GetString(), Is.EqualTo(TheRule));
            Assert.That(met.GetProperty("module").GetString(), Is.EqualTo(TheGame));
            Assert.That(met.GetProperty("tick").GetInt64(), Is.EqualTo(TheTickTheFaultIsPlantedOn));
            Assert.That(met.GetProperty("scenario").GetString(), Is.EqualTo("idle:planted-fault"));
            Assert.That(
                met.GetProperty("checkpointsCompared").GetInt32(), Is.EqualTo(TheCheckpointsBeforeTheFault));
            Assert.That(
                met.GetProperty("checkpoints").GetInt32(), Is.EqualTo(TheCheckpointsBeforeTheFault));
        });
    }

    private int RunTheScenario(out string output)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", ScenarioPath, "--runs", _runs.Path, "--threads", OneThread],
            written,
            problems,
            new FakeClock(Now),
            ModuleCatalog.OfTheEngine);
        output = written.ToString() + problems.ToString();
        return exitCode;
    }

    // The packs the playback is handed are the ones the file names, read out of the file itself and resolved
    // against its own folder, as CI hands them to the native binary: a replay of a world built from content
    // is refused without them.
    private int ReplayTheBundle(out string output)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        string[] packs = [.. ScenarioFile.ReadFrom(ScenarioPath).Packs.SelectMany(pack => new[] { "--pack", pack })];
        var exitCode = Program.Run(
            ["replay", Path.Combine(_runs.Runs()[0], "failure.ebun"), "--threads", OneThread, "--json", .. packs],
            written,
            problems,
            new FakeClock(Now),
            ModuleCatalog.OfTheEngine);
        output = written.ToString();
        return exitCode;
    }
}
