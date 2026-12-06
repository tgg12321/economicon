// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Benchmarks.Tests;

public class DiagLoadBenchmarkTests
{
    [Test]
    public void Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread()
    {
        // Far fewer ticks than the benchmark's 10,000, so a Debug build stays inside the fast tier's second.
        var cost = DiagLoadBenchmark.Run(warmUpTicks: 100, measuredTicks: 50);

        Assert.That(cost.ThreadBytes, Is.Zero);
        Assert.That(cost.Median, Is.GreaterThan(TimeSpan.Zero));
        Assert.That(cost.Percentile99, Is.GreaterThanOrEqualTo(cost.Median));
        Assert.That(cost.Maximum, Is.GreaterThanOrEqualTo(cost.Percentile99));
    }
}
