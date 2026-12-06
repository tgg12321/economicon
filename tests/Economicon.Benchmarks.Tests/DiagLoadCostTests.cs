// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Benchmarks.Tests;

public class DiagLoadCostTests
{
    [Test]
    public void Of_TickTimes_GivesTheMedianThe99thPercentileAndTheMaximum()
    {
        // 1 to 200 microseconds, slowest first: half of the ticks take at most 100, 99 in 100 at most 198.
        var tickTimes = Enumerable.Range(1, 200).Reverse().Select(Microseconds).ToArray();

        var cost = DiagLoadCost.Of(tickTimes, threadBytes: 0, processBytes: 6_192);

        Assert.That(cost, Is.EqualTo(
            new DiagLoadCost(Microseconds(100), Microseconds(198), Microseconds(200), ThreadBytes: 0, ProcessBytes: 6_192)));
    }

    // The budget of goal m0-diagnostics (Performance). What the whole process allocated is reported, not
    // judged: the runtime's own threads allocate a few KB now and then (progress.md, T7).
    [TestCase(200, 400, 2_000, 0, 6_192, ExpectedResult = true)]
    [TestCase(201, 400, 2_000, 0, 0, ExpectedResult = false)]
    [TestCase(200, 401, 2_000, 0, 0, ExpectedResult = false)]
    [TestCase(200, 400, 2_001, 0, 0, ExpectedResult = false)]
    [TestCase(200, 400, 2_000, 1, 1, ExpectedResult = false)]
    public bool IsWithinBudget_AtAndJustOverEachLimit(int median, int percentile99, int maximum, long threadBytes, long processBytes) =>
        new DiagLoadCost(Microseconds(median), Microseconds(percentile99), Microseconds(maximum), threadBytes, processBytes)
            .IsWithinBudget;

    [Test]
    public void Describe_WithinBudget_GivesTheNumbersTheBudgetAndThatItIsMet()
    {
        var cost = new DiagLoadCost(
            TimeSpan.FromMicroseconds(56.94), Microseconds(181), TimeSpan.FromMicroseconds(1_698.4), ThreadBytes: 0, ProcessBytes: 6_192);

        Assert.That(cost.Describe(), Is.EqualTo(
            "median 56.9 us, 99th percentile 181.0 us, maximum 1698.4 us; allocated 0 B on the tick's thread, 6192 B in the whole process\n" +
            "budget: median 200 us, 99th percentile 400 us, maximum 2000 us, 0 B on the tick's thread: met"));
    }

    [Test]
    public void Describe_OverBudget_SaysItIsNotMet()
    {
        var cost = new DiagLoadCost(Microseconds(57), Microseconds(181), Microseconds(7_272), ThreadBytes: 0, ProcessBytes: 0);

        Assert.That(cost.Describe(), Does.EndWith("0 B on the tick's thread: NOT MET"));
    }

    private static TimeSpan Microseconds(int microseconds) => TimeSpan.FromMicroseconds(microseconds);
}
