// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ bench</c> says about a scenario that takes snapshots while it runs: each save it took, with
/// the tick it was taken in, what that tick and the background thread took, and the bytes it was, became and
/// allocated; and what it does with a fault the scenario found in its own pass. Measured on
/// <see cref="TestBench"/>, so every number is the same on every machine
/// (work/m1-measurement/questions.md, A4).
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class BenchSaveReportTests
{
    private const string Scenario = "test:saves";

    // Design section 9: 0 a pass, 1 a scenario that failed its own check.
    private const int Ok = 0;
    private const int ScenarioFailed = 1;

    private const string FileName = "baselines.jsonl";

    // Two saves of one pass, in the clock's own microseconds: the report turns them into nanoseconds.
    private static readonly ScenarioSave[] TwoSaves =
    [
        new(Tick: 100, TickTimestamps: 4_000, BackgroundTimestamps: 70_000, UncompressedBytes: 36_000_000,
            CompressedBytes: 29_000_000, BackgroundAllocatedBytes: 32),
        new(Tick: 200, TickTimestamps: 3_900, BackgroundTimestamps: 68_000, UncompressedBytes: 36_000_000,
            CompressedBytes: 29_100_000, BackgroundAllocatedBytes: 32),
    ];

    private static readonly long[] TheTicksTheSavesWereTakenIn = [100, 200];

    [Test]
    public void Bench_AScenarioThatTookSaves_CarriesEveryOneOfThemInTheJsonInTheOrderTheyWereTaken()
    {
        var run = RunWith(saves: () => TwoSaves, faults: null);

        var reported = SavesIn(run.Output);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok));
            Assert.That(reported, Has.Length.EqualTo(2));
            Assert.That(TicksOf(reported), Is.EqualTo(TheTicksTheSavesWereTakenIn));
        });
    }

    [Test]
    public void Bench_AScenarioThatTookSaves_ReportsTheirTimesInNanosecondsAndTheirBytesAsTheyAre()
    {
        var run = RunWith(saves: () => TwoSaves, faults: null);

        var first = SavesIn(run.Output)[0];
        Assert.Multiple(() =>
        {
            // A microsecond of the rig's clock is a thousand nanoseconds (FakeClock).
            Assert.That(NumberIn(first, "tickNanoseconds"), Is.EqualTo(4_000_000));
            Assert.That(NumberIn(first, "backgroundNanoseconds"), Is.EqualTo(70_000_000));
            Assert.That(NumberIn(first, "uncompressedBytes"), Is.EqualTo(36_000_000));
            Assert.That(NumberIn(first, "compressedBytes"), Is.EqualTo(29_000_000));
            Assert.That(NumberIn(first, "backgroundAllocatedBytes"), Is.EqualTo(32));
        });
    }

    [Test]
    public void Bench_AScenarioThatTookSaves_SaysSoInOneLineOfTheTextReport()
    {
        var run = RunWith(saves: () => TwoSaves, faults: null, json: false);

        Assert.That(run.Output, Does.Contain("saves 2"));
    }

    [Test]
    public void Bench_AScenarioThatTookNoSave_SaysNothingAboutSavesAtAll()
    {
        var run = RunWith(saves: null, faults: null);

        Assert.Multiple(() =>
        {
            Assert.That(run.Output, Does.Not.Contain("\"saves\":["));
            Assert.That(run.ExitCode, Is.EqualTo(Ok));
        });
    }

    [Test]
    public void Bench_AScenarioThatFoundAFaultInItsOwnPass_FailsIt_AndSaysWhatItFound()
    {
        var run = RunWith(saves: null, faults: () => ["3 collections of generation 2"], json: false);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(run.Output, Does.Contain($"{Scenario}: 3 collections of generation 2"));
            Assert.That(run.Output, Does.Contain("FAILED"));
        });
    }

    [Test]
    public void Bench_AScenarioThatFoundNoFaultInItsOwnPass_Passes()
    {
        var run = RunWith(saves: null, faults: static () => []);

        Assert.That(run.ExitCode, Is.EqualTo(Ok));
    }

    // One pass of a scenario that may report saves and faults, with a baseline stored for it so that the
    // missing one is not the failure under test.
    private static (int ExitCode, string Output, string Error) RunWith(
        Func<IReadOnlyList<ScenarioSave>>? saves, Func<IReadOnlyList<string>>? faults, bool json = true)
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, Scenario, new ScenarioBaseline(50_000, 50_000, 50_000));
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        string[] arguments = json
            ? ["bench", "test", "--json", "--baselines", path]
            : ["bench", "test", "--baselines", path];
        var exitCode = Program.Run(
            arguments,
            output,
            error,
            clock,
            TestBench.Host,
            [FiftyMicrosecondTicks(clock, saves, faults)]);

        return (exitCode, output.ToString(), error.ToString());
    }

    // The rig's fifty-microsecond ticks, saying what this pass saved and what it found wrong with itself.
    private static BenchmarkScenario FiftyMicrosecondTicks(
        FakeClock clock, Func<IReadOnlyList<ScenarioSave>>? saves, Func<IReadOnlyList<string>>? faults) =>
        new(
            Scenario, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
            _ => _ => clock.Advance(49))
        {
            Saves = saves,
            Faults = faults,
        };

    private static JsonElement[] SavesIn(string json) =>
        [.. JsonDocument.Parse(json).RootElement
            .GetProperty("scenarios")[0]
            .GetProperty("saves")
            .EnumerateArray()];

    private static long[] TicksOf(JsonElement[] saves)
    {
        var ticks = new long[saves.Length];
        for (var save = 0; save < saves.Length; save++)
        {
            ticks[save] = NumberIn(saves[save], "tick");
        }

        return ticks;
    }

    private static long NumberIn(JsonElement save, string name) => save.GetProperty(name).GetInt64();
}
