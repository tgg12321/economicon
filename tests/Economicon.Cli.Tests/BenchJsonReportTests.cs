// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// `econ bench &lt;suite&gt; --json`: one JSON object on standard output holding what the text report prints,
/// the machine it ran on and, per scenario, the baseline it was compared with. Measured on
/// <see cref="TestBench"/>, so every number is the same on every machine (work/m1-measurement/questions.md,
/// A4).
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class BenchJsonReportTests
{
    // Design section 9: 0 ok, 1 a scenario failed, 2 a usage error, 3 an engine error.
    private const int ScenarioFailed = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;

    private const string FileName = "baselines.jsonl";

    private const string UsageLine =
        "Usage: econ bench <suite> [--json] [--record] [--baselines <file>] [--against <commit>] "
        + "[--pictures <folder>] [--only <scenario>] (repeatable) [--hitch-over <microseconds>] "
        + "[--nightly] [--for-a-suite-run] "
        + "[--measured-earlier <scenario>=<median>,<99th>,<maximum>] (repeatable).";

    // What a scenario below says its pass produced: a Fixed64 with a digit in every decimal place, so the
    // text the report carries is the whole of the form Fixed64.ToString() gives.
    private static readonly Fixed64 TheProducedValue = Fixed64.FromRaw(-0x0FED_CBA9_8765_4321);

    private const string TheProducedValueAsText = "-267242409.5288888889";

    [Test]
    public void BenchJson_ASuiteWithinItsBudgetsAndBaselines_PrintsOneObjectHoldingTheTextReportsNumbers_AndExitsZero()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000),
            TestBench.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, "test:two", new ScenarioBaseline(10_000, 10_000, 100_000),
            TestBench.BesideTheRestOfItsSuite);

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], TwoScenarios);
        var asText = TestBench.Run(["bench", "test", "--baselines", path], TwoScenarios);

        Assert.That(asJson.ExitCode, Is.Zero);
        Assert.That(asJson.Error, Is.Empty);

        // Parsing the whole of standard output: anything after the object, or a second one, is a JsonException.
        using var report = JsonDocument.Parse(asJson.Output);
        var root = report.RootElement;
        Assert.That(root.ValueKind, Is.EqualTo(JsonValueKind.Object));
        Assert.That(root.GetProperty("suite").GetString(), Is.EqualTo("test"));
        Assert.That(Machine(root), Is.EqualTo(TestBench.Machine));
        Assert.That(
            root.GetProperty("allowedProcessors").GetString(), Is.EqualTo(TestBench.AllowedProcessors));
        Assert.That(root.GetProperty("baselineFile").GetString(), Is.EqualTo(Path.GetFullPath(path)));
        Assert.That(root.GetProperty("passed").GetInt32(), Is.EqualTo(2));
        Assert.That(root.GetProperty("failed").GetInt32(), Is.Zero);

        // The scenarios in the order they were handed in and ran (questions.md, A8).
        var scenarios = root.GetProperty("scenarios");
        Assert.That(scenarios.GetArrayLength(), Is.EqualTo(2));
        var two = scenarios[0];
        Assert.That(two.GetProperty("scenario").GetString(), Is.EqualTo("test:two"));
        Assert.That(two.GetProperty("passes").GetBoolean(), Is.True);
        Assert.That(two.GetProperty("failures").GetArrayLength(), Is.Zero);
        Assert.That(two.GetProperty("medianNanoseconds").GetInt64(), Is.EqualTo(10_000));
        Assert.That(two.GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(10_000));
        Assert.That(two.GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(100_000));
        Assert.That(two.GetProperty("hitches").GetInt32(), Is.Zero);
        Assert.That(two.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
        Assert.That(Baseline(two), Is.EqualTo(new ScenarioBaseline(10_000, 10_000, 100_000)));

        // And the same numbers the text report printed for each, read back out of the object.
        Assert.That(asText.Output, Does.Contain(TextLineOf(two)).And.Contain(TextLineOf(scenarios[1])));
    }

    [Test]
    public void BenchJson_AScenarioWithNoBaselineForThisMachine_SaysThereIsNone_AndWhatFailed_AndExitsOne()
    {
        // A file in a folder that does not exist, handed in relative: there are no baselines in it, nothing
        // reads or writes it, and the report says which file that was, as a full path, as the text report does.
        const string NoSuchFile = "baselines-of-no-folder/baselines.jsonl";

        var run = TestBench.Run(["bench", "test", "--json", "--baselines", NoSuchFile], OneFiftyMicrosecondScenario);

        Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
        using var report = JsonDocument.Parse(run.Output);
        Assert.That(
            report.RootElement.GetProperty("baselineFile").GetString(), Is.EqualTo(Path.GetFullPath(NoSuchFile)));
        Assert.That(Path.Exists(Path.GetDirectoryName(Path.GetFullPath(NoSuchFile))), Is.False);
        Assert.That(report.RootElement.GetProperty("passed").GetInt32(), Is.Zero);
        Assert.That(report.RootElement.GetProperty("failed").GetInt32(), Is.EqualTo(1));
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.That(scenario.GetProperty("passes").GetBoolean(), Is.False);
        Assert.That(scenario.GetProperty("medianNanoseconds").GetInt64(), Is.EqualTo(50_000));
        Assert.That(scenario.GetProperty("baseline").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(scenario.GetProperty("againstTheBaseline").GetArrayLength(), Is.Zero);
        Assert.That(scenario.GetProperty("failures").GetArrayLength(), Is.EqualTo(1));
        Assert.That(
            scenario.GetProperty("failures")[0].GetString(),
            Is.EqualTo("test:one: the baseline for this machine is missing, so nothing says whether it got "
                + "slower. Record it on a quiet machine."));
    }

    // Changed by this goal's fourth *Done when* item: the difference from the stored baseline used to be a
    // failure and is information now, in its own field beside an empty `failures`.
    [Test]
    public void BenchJson_ABaselineWhoseStoredMedianIsHalfTheMeasuredOne_HoldsItAgainstTheBaseline_AndExitsZero()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, "test:one", new ScenarioBaseline(25_000, 50_000, 50_000));

        // --json after the baseline file: the options are read in either order after the suite.
        var run = TestBench.Run(["bench", "test", "--baselines", path, "--json"], OneFiftyMicrosecondScenario);

        Assert.That(run.ExitCode, Is.Zero);
        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.That(scenario.GetProperty("failures").EnumerateArray().Select(static f => f.GetString()), Is.Empty);
        Assert.That(scenario.GetProperty("failures").GetArrayLength(), Is.Zero);
        Assert.That(Baseline(scenario), Is.EqualTo(new ScenarioBaseline(25_000, 50_000, 50_000)));
        Assert.That(
            AgainstTheBaseline(scenario),
            Is.EqualTo(new[]
            {
                "test:one: the median of 50000 ns is +100.0 % against its baseline of 25000 ns, more than the "
                    + "10 % tolerance.",
                "test:one: the 99th percentile of 50000 ns is +0.0 % against its baseline of 50000 ns.",
            }));
    }

    [Test]
    public void BenchJson_AScenarioWhoseEveryNumberIsDifferent_HoldsTheLineTheTextReportPrintsForIt_AndExitsOne()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);

        // The baseline holds the measured numbers, so the scenario fails on its own budget and its bytes alone.
        BaselineFile.ReadFrom(path)
            .Record(TestBench.Machine, "test:slow", new ScenarioBaseline(3_000_000, 5_000_000, 10_000_000));
        object? kept = null;

        // 98 measured ticks of 3 ms, one of 5 and one of 10, with one object allocated on the tick's thread:
        // the median, the 99th percentile, the maximum, the hitch count and the bytes are five different
        // numbers and none of them is zero. Every tick is over the 2 ms maximum budget, so all 100 are hitches.
        BenchmarkScenario[] EveryNumberDifferent(FakeClock clock) =>
        [
            new(
                "test:slow",
                TestBench.WarmUpTicks,
                TestBench.MeasuredTicks,
                TestBench.Budget,
                _ => tick =>
                {
                    clock.Advance(MicrosecondsOfTick(tick) - 1);
                    if (tick == TestBench.LastTick)
                    {
                        kept = new object();
                    }
                }),
        ];

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], EveryNumberDifferent);
        var asText = TestBench.Run(["bench", "test", "--baselines", path], EveryNumberDifferent);

        Assert.That(kept, Is.Not.Null);
        Assert.That(asJson.ExitCode, Is.EqualTo(ScenarioFailed));
        using var report = JsonDocument.Parse(asJson.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.That(scenario.GetProperty("medianNanoseconds").GetInt64(), Is.EqualTo(3_000_000));
        Assert.That(scenario.GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(5_000_000));
        Assert.That(scenario.GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(10_000_000));
        Assert.That(scenario.GetProperty("hitches").GetInt32(), Is.EqualTo(TestBench.MeasuredTicks));
        Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.GreaterThan(0));
        Assert.That(asText.Output, Does.Contain(TextLineOf(scenario)));
    }

    // A drawn scenario that loads while it draws is judged on the frame thread's own bytes, so the report
    // says which of the pass's bytes were the tick thread's and leaves the rest to be read off the total
    // (work/m4-frame-bench/goal.md, "Loading and refill remain inside the measured proof").
    [Test]
    public void BenchJson_AScenarioThatAllocatesOnItsOtherThreads_ReportsTheTickThreadsOwnBytesApart()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var onOtherThreads = 0L;

        BenchmarkScenario[] LoadingWhileItTicks(FakeClock clock) =>
        [
            new(
                "test:loads-while-it-ticks",
                TestBench.WarmUpTicks,
                TestBench.MeasuredTicks,
                TestBench.Budget,
                _ =>
                {
                    onOtherThreads = 0;
                    return _ =>
                    {
                        onOtherThreads += 64;
                        clock.Advance(49);
                    };
                })
            {
                MayAllocate = true,
                TickThreadMustAllocateNothing = true,
                AllocatedOnOtherThreads = () => onOtherThreads,
            },
        ];

        var run = TestBench.Run(["bench", "test", "--json", "--baselines", path], LoadingWhileItTicks);

        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.EqualTo(6_400));
        Assert.That(scenario.GetProperty("allocatedOnTheTickThread").GetInt64(), Is.Zero);
        Assert.That(scenario.GetProperty("failures").ToString(), Does.Not.Contain("bytes"));
    }

    // A usage error is a line on standard error and nothing on standard output, whether --json was asked for
    // or not: an object saying what the verb was asked for is nothing a caller could use (progress.md, T16).
    // A word starting with '-' in the suite's place is a mistyped option, so it is the usage line that is
    // printed and not "unknown suite".
    [TestCase("Unknown suite 'nosuchsuite'", "nosuchsuite", "--json")]
    [TestCase(UsageLine, "test", "--json", "extra")]
    [TestCase(UsageLine, "--json")]
    public void BenchJson_AUsageError_PrintsNoObject_AndExitsTwo(string message, params string[] options)
    {
        var run = TestBench.Run(["bench", .. options], OneFiftyMicrosecondScenario);

        Assert.That(run.ExitCode, Is.EqualTo(UsageError));
        Assert.That(run.Output, Is.Empty);
        Assert.That(run.Error, Does.StartWith(message));
    }

    [Test]
    public void BenchJson_ABaselineFileThatCannotBeRead_PrintsNoObject_AndExitsThree()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        File.WriteAllText(path, "{\"scenario\":\"test:one\"}\n");

        var run = TestBench.Run(["bench", "test", "--json", "--baselines", path], OneFiftyMicrosecondScenario);

        Assert.That(run.ExitCode, Is.EqualTo(EngineError));
        Assert.That(run.Output, Is.Empty);
        Assert.That(run.Error, Does.StartWith($"Cannot read '{path}' as baselines: line 1 is not a baseline"));
    }

    // A Fixed64 reaches a reader of econ's JSON through a scenario's own line, and it reaches it as the
    // decimal text Fixed64.ToString() gives: the form the engine prints a fixed-point number in everywhere
    // (work/m1-fixed-math/goal.md, *Done when*, "Visible").
    [Test]
    public void BenchJson_AScenarioThatSaysWhatItsPassProduced_CarriesThatTextAndSoDoesTheTextReport()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], OneScenarioThatProducesAFixed64);
        var asText = TestBench.Run(["bench", "test", "--baselines", path], OneScenarioThatProducesAFixed64);

        using var report = JsonDocument.Parse(asJson.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];

        Assert.That(asJson.ExitCode, Is.Zero);
        Assert.That(scenario.GetProperty("produced").GetString(), Is.EqualTo(TheProducedValueAsText));
        Assert.That(asText.Output, Does.Contain($"produced {TheProducedValueAsText}"));
    }

    // A scenario that says nothing beyond its times carries no value, as a scenario with no baseline carries
    // none: the field is there and empty, so a reader always finds it, and the text report says nothing.
    [Test]
    public void BenchJson_AScenarioThatSaysNothingAboutItsPass_CarriesNoProducedValue()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], OneFiftyMicrosecondScenario);
        var asText = TestBench.Run(["bench", "test", "--baselines", path], OneFiftyMicrosecondScenario);

        using var report = JsonDocument.Parse(asJson.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];

        Assert.That(asJson.ExitCode, Is.Zero);
        Assert.That(scenario.GetProperty("produced").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(asText.Output, Does.Not.Contain("produced"));
    }

    // A count reaches a reader of econ's JSON as a number in a field of its own, under the name the scenario
    // gave it, and the text report says the same (work/m1-table-stores-hashing/goal.md, *Done when*, item 4).
    [Test]
    public void BenchJson_AScenarioThatCountsWhatItsPassDid_CarriesEachCountInAFieldOfItsOwn_AndSoDoesTheTextReport()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], OneScenarioThatCountsTwoThings);
        var asText = TestBench.Run(["bench", "test", "--baselines", path], OneScenarioThatCountsTwoThings);

        using var report = JsonDocument.Parse(asJson.Output);
        var counts = report.RootElement.GetProperty("scenarios")[0].GetProperty("counts");

        Assert.That(asJson.ExitCode, Is.Zero);
        Assert.That(counts.GetProperty("storesHashed").GetInt64(), Is.EqualTo(long.MaxValue));
        Assert.That(counts.GetProperty("storesSkipped").GetInt64(), Is.Zero);

        // By name, whatever order the scenario gave them in: the report reads the same on every run.
        Assert.That(counts.GetRawText(), Is.EqualTo($"{{\"storesHashed\":{long.MaxValue},\"storesSkipped\":0}}"));
        Assert.That(
            asText.Output,
            Does.Contain($"        counted storesHashed {long.MaxValue}{Environment.NewLine}        counted storesSkipped 0"));
    }

    // A scenario that counts nothing carries no counts, as one that produced nothing carries no value: the
    // field is there and empty, so a reader always finds it, and the text report says nothing.
    [Test]
    public void BenchJson_AScenarioThatCountsNothing_CarriesNoCounts()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], OneFiftyMicrosecondScenario);
        var asText = TestBench.Run(["bench", "test", "--baselines", path], OneFiftyMicrosecondScenario);

        using var report = JsonDocument.Parse(asJson.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];

        Assert.That(asJson.ExitCode, Is.Zero);
        Assert.That(scenario.GetProperty("counts").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(asText.Output, Does.Not.Contain("counted"));
    }

    // A rendering scenario's own report of its last tick, which for sprites-load is the frame report
    // (work/m4-render-core/goal.md, *Zero allocation and benchmark*): it reaches a reader of econ's JSON as
    // one nested object, not as text, so every field of it can be read back as the number or string it is.
    [Test]
    public void BenchJson_AScenarioThatReportsItsLastTick_CarriesThatReportAsANestedObject_AndSoDoesTheTextReport()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], OneScenarioThatReportsItsLastTick);
        var asText = TestBench.Run(["bench", "test", "--baselines", path], OneScenarioThatReportsItsLastTick);

        using var report = JsonDocument.Parse(asJson.Output);
        var lastTick = report.RootElement.GetProperty("scenarios")[0].GetProperty("lastTick");

        Assert.That(asJson.ExitCode, Is.Zero);
        Assert.That(lastTick.ValueKind, Is.EqualTo(JsonValueKind.Object));
        Assert.That(lastTick.GetProperty("frameTimeMilliseconds").GetDouble(), Is.EqualTo(3.5).Within(0.0001));
        Assert.That(lastTick.GetProperty("spritesDrawn").GetInt32(), Is.EqualTo(100_000));
        Assert.That(lastTick.GetProperty("passes")[0].GetProperty("pass").GetString(), Is.EqualTo("shadows"));
        Assert.That(asText.Output, Does.Contain($"last tick {TheLastTickReport}"));
    }

    // A scenario that reports no last tick carries none, as one that produced nothing carries no value: the
    // field is there and empty, so a reader always finds it, and the text report says nothing.
    [Test]
    public void BenchJson_AScenarioThatReportsNoLastTick_CarriesNone()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], OneFiftyMicrosecondScenario);
        var asText = TestBench.Run(["bench", "test", "--baselines", path], OneFiftyMicrosecondScenario);

        using var report = JsonDocument.Parse(asJson.Output);
        var scenario = report.RootElement.GetProperty("scenarios")[0];

        Assert.That(asJson.ExitCode, Is.Zero);
        Assert.That(scenario.GetProperty("lastTick").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(asText.Output, Does.Not.Contain("last tick"));
    }

    private static long MicrosecondsOfTick(long tick) => tick switch
    {
        TestBench.LastTick => 10_000,
        TestBench.LastTick - 1 => 5_000,
        _ => 3_000,
    };

    private static BenchmarkScenario[] OneFiftyMicrosecondScenario(FakeClock clock) =>
        [TestBench.FiftyMicrosecondTicks(clock, "test:one")];

    // The scenario reports the Fixed64 its pass made, as the engine's fixed-math scenario reports the sum of
    // its products (EngineSuite).
    private static BenchmarkScenario[] OneScenarioThatProducesAFixed64(FakeClock clock) =>
        [TestBench.FiftyMicrosecondTicks(clock, "test:one", () => TheProducedValue.ToString())];

    // Two counts, handed in against the order of their names, one of them the largest a count can be.
    private static BenchmarkScenario[] OneScenarioThatCountsTwoThings(FakeClock clock) =>
    [
        TestBench.FiftyMicrosecondTicks(
            clock,
            "test:one",
            counts: () => new Dictionary<string, long>(StringComparer.Ordinal)
            {
                ["storesSkipped"] = 0,
                ["storesHashed"] = long.MaxValue,
            }),
    ];

    // The shape of a frame report, shortened: a number, a whole number and an array of objects, so a reader
    // of the nested object gets each back as what it is (FrameReport.ToJson, Economicon.Render).
    private const string TheLastTickReport =
        """{"frameTimeMilliseconds":3.5,"spritesDrawn":100000,"passes":[{"pass":"shadows"}]}""";

    private static BenchmarkScenario[] OneScenarioThatReportsItsLastTick(FakeClock clock) =>
        [TestBench.FiftyMicrosecondTicks(clock, "test:one", lastTickJson: () => TheLastTickReport)];

    // Handed in the other way round, so the report's order is the pass's and not the name's.
    private static BenchmarkScenario[] TwoScenarios(FakeClock clock) =>
        [TestBench.TenMicrosecondTicksAndOneLongOne(clock, "test:two"), TestBench.FiftyMicrosecondTicks(clock, "test:one")];

    private static Machine Machine(JsonElement report)
    {
        var machine = report.GetProperty("machine");
        return new Machine(
            machine.GetProperty("cpu").GetString()!,
            machine.GetProperty("architecture").GetString()!,
            machine.GetProperty("os").GetString()!,
            machine.GetProperty("logicalProcessors").GetInt32());
    }

    // The lines the text report prints under the scenario's own, in their order: the JSON carries exactly
    // what a reader of the text report sees.
    private static string[] AgainstTheBaseline(JsonElement scenario)
    {
        var lines = scenario.GetProperty("againstTheBaseline");
        var said = new string[lines.GetArrayLength()];
        for (var line = 0; line < said.Length; line++)
        {
            said[line] = lines[line].GetString()!;
        }

        return said;
    }

    private static ScenarioBaseline Baseline(JsonElement scenario)
    {
        var baseline = scenario.GetProperty("baseline");
        return new ScenarioBaseline(
            baseline.GetProperty("medianNanoseconds").GetInt64(),
            baseline.GetProperty("percentile99Nanoseconds").GetInt64(),
            baseline.GetProperty("maximumNanoseconds").GetInt64());
    }

    // The line the text report prints for a scenario, built from the JSON object's own numbers: both reports
    // say the same only if this is the line the text report really printed.
    private static string TextLineOf(JsonElement scenario) =>
        $"{(scenario.GetProperty("passes").GetBoolean() ? "ok" : "FAILED"),-8}"
        + $"{scenario.GetProperty("scenario").GetString()}: "
        + $"median {scenario.GetProperty("medianNanoseconds").GetInt64()} ns, "
        + $"99th percentile {scenario.GetProperty("percentile99Nanoseconds").GetInt64()} ns, "
        + $"maximum {scenario.GetProperty("maximumNanoseconds").GetInt64()} ns, "
        + $"hitches {scenario.GetProperty("hitches").GetInt32()}, "
        + $"bytes {scenario.GetProperty("allocatedBytes").GetInt64()}";
}
