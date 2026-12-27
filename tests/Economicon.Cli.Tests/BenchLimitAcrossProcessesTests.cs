// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A scenario that limits its median to a share of another scenario's, or allows itself to add a share of
/// another's, when the two are measured in processes of their own: a child measures one scenario and can
/// measure no other, so the run that started it hands over the three times the scenario its limit names
/// measured earlier in the pass (goal.md, <c>Done when</c>, item 2; `--measured-earlier`). Measured on
/// <see cref="TestBench"/>, so every number is the same on every machine.
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
internal sealed class BenchLimitAcrossProcessesTests
{
    private const string FileName = "baselines.jsonl";

    private const string TheOneItNames = "test:one-thread";
    private const string TheLimitedOne = "test:eight-threads";

    /// <summary>What the named scenario measured, as the word a child is handed it in.</summary>
    private const string AsAChildIsHandedIt = $"{TheOneItNames}=50000,50000,50000";

    /// <summary>Half of the named scenario's median, which is what the limited one allows itself.</summary>
    private const int HalfOfIt = 50;

    /// <summary>Two fifths of it, so the ratio is a number neither at the limit nor over it.</summary>
    private const long TwoFifthsOfItMicroseconds = 20;

    /// <summary>
    /// The reading is the same number whichever way the pair was measured: the ratio is the limited
    /// scenario's median over the named one's, and the named one's median is the same fact whether this
    /// process measured it or the run that started this one did.
    /// </summary>
    [Test]
    public void Bench_AMedianLimitReadAgainstAScenarioMeasuredEarlier_IsTheReadingThePairInOneProcessGives()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);

        var inOneProcess = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path], ThePairMeasuredAtOnce);
        var acrossTwo = TestBench.Run(
            [
                "bench", "test", "--json", "--baselines", path, "--only", TheLimitedOne,
                "--measured-earlier", AsAChildIsHandedIt,
            ],
            ThePairMeasuredAtOnce);

        Assert.That(TheLimitReadFor(TheLimitedOne, acrossTwo.Output), Is.Not.Null);
        Assert.That(
            TheLimitReadFor(TheLimitedOne, acrossTwo.Output),
            Is.EqualTo(TheLimitReadFor(TheLimitedOne, inOneProcess.Output)));
    }

    /// <summary>
    /// The same of an allowance over another scenario's times, which reads all three of them rather than the
    /// median alone (<see cref="AddedCost"/>).
    /// </summary>
    [Test]
    public void Bench_AnAddedCostReadAgainstAScenarioMeasuredEarlier_IsTheDifferenceThePairInOneProcessGives()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);

        var inOneProcess = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path], ThePairThatAddsCost);
        var acrossTwo = TestBench.Run(
            [
                "bench", "test", "--json", "--baselines", path, "--only", TheLimitedOne,
                "--measured-earlier", AsAChildIsHandedIt,
            ],
            ThePairThatAddsCost);

        Assert.That(TheAddedCostFor(TheLimitedOne, acrossTwo.Output), Is.Not.Null);
        Assert.That(
            TheAddedCostFor(TheLimitedOne, acrossTwo.Output),
            Is.EqualTo(TheAddedCostFor(TheLimitedOne, inOneProcess.Output)));
    }

    /// <summary>
    /// A run handed nothing about the scenario its limit names reports no reading and fails the scenario,
    /// which is what a pass in one process does when that scenario did not run before it. A limit quietly
    /// not read would look like a limit that held.
    /// </summary>
    [Test]
    public void Bench_ALimitWhoseScenarioWasNeitherMeasuredNorHandedOver_ReportsNoReadingAndFails()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);

        var run = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path, "--only", TheLimitedOne], ThePairMeasuredAtOnce);

        Assert.That(run.ExitCode, Is.EqualTo(1));
        Assert.That(TheLimitReadFor(TheLimitedOne, run.Output), Is.Null);
        using var report = JsonDocument.Parse(run.Output);
        Assert.That(
            report.RootElement.GetProperty("scenarios")[0].GetProperty("failures")[0].GetString(),
            Does.Contain($"limited to {HalfOfIt} % of {TheOneItNames}'s")
                .And.Contain("did not run before it in this pass"));
    }

    [TestCase("", TestName = "Bench_MeasuredEarlierWithNothingAtAll_IsAUsageError")]
    [TestCase("test:one-thread", TestName = "Bench_MeasuredEarlierWithNoTimes_IsAUsageError")]
    [TestCase("test:one-thread=1,2", TestName = "Bench_MeasuredEarlierWithTwoTimes_IsAUsageError")]
    [TestCase("test:one-thread=1,2,3,4", TestName = "Bench_MeasuredEarlierWithFourTimes_IsAUsageError")]
    [TestCase("test:one-thread=1,2,three", TestName = "Bench_MeasuredEarlierWithATimeThatIsNotANumber_IsAUsageError")]
    [TestCase("test:one-thread=1,2,-3", TestName = "Bench_MeasuredEarlierWithANegativeTime_IsAUsageError")]
    [TestCase("=1,2,3", TestName = "Bench_MeasuredEarlierWithNoScenario_IsAUsageError")]
    public void Bench_MeasuredEarlierThatSaysNoMeasurement_IsAUsageError(string word)
    {
        var run = TestBench.Run(["bench", "test", "--measured-earlier", word], ThePairMeasuredAtOnce);

        Assert.That(run.ExitCode, Is.EqualTo(2));
        Assert.That(run.Error, Does.Contain("Usage: econ bench"));
    }

    // The reading the report carries for a scenario, as its raw JSON, or none where it carries none.
    private static string? TheLimitReadFor(string scenario, string report) =>
        TheFieldOf(scenario, report, "medianLimit");

    private static string? TheAddedCostFor(string scenario, string report) =>
        TheFieldOf(scenario, report, "addedCost");

    private static string? TheFieldOf(string scenario, string report, string field)
    {
        using var parsed = JsonDocument.Parse(report);
        foreach (var row in parsed.RootElement.GetProperty("scenarios").EnumerateArray())
        {
            if (string.Equals(row.GetProperty("scenario").GetString(), scenario, StringComparison.Ordinal))
            {
                var read = row.GetProperty(field);
                return read.ValueKind == JsonValueKind.Null ? null : read.GetRawText();
            }
        }

        return null;
    }

    // The named scenario first, as a suite runs its scenarios in the order they were handed in.
    private static BenchmarkScenario[] ThePairMeasuredAtOnce(FakeClock clock) =>
    [
        TestBench.FiftyMicrosecondTicks(clock, TheOneItNames),
        Limited(clock, new MedianLimit(TheOneItNames, HalfOfIt)),
    ];

    private static BenchmarkScenario[] ThePairThatAddsCost(FakeClock clock) =>
    [
        TestBench.FiftyMicrosecondTicks(clock, TheOneItNames),
        AddingCost(clock, new AddedCostLimit(TheOneItNames, PercentOfItsMedian: HalfOfIt)),
    ];

    private static BenchmarkScenario Limited(FakeClock clock, MedianLimit limit) =>
        new(
            TheLimitedOne, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
            _ => _ => clock.Advance(TwoFifthsOfItMicroseconds - 1))
        {
            MedianLimit = limit,
        };

    private static BenchmarkScenario AddingCost(FakeClock clock, AddedCostLimit allowance) =>
        new(
            TheLimitedOne, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
            _ => _ => clock.Advance(TwoFifthsOfItMicroseconds - 1))
        {
            AddedCostLimit = allowance,
        };
}
