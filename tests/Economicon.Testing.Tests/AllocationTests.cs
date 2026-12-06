// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Testing.Tests;

// Apart from the fixtures that run in parallel: the runtime charges a table it shares between threads to
// whichever thread is calling when another thread's calls fill it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class AllocationTests
{
    // 0 + 1 + ... + 10,999: what 1,000 warm-up runs and 10,000 measured ones add up when each adds its number.
    private const long SumOfRunNumbersBelowElevenThousand = 10_999L * 11_000 / 2;

    [Test]
    public void Measure_WarmUpAndMeasuredRuns_RunsTheCodeOncePerRunHandingItTheRunsNumber()
    {
        var runs = new List<int>();

        Allocation.Measure(warmUpRuns: 2, measuredRuns: 3, runs.Add);

        Assert.That(runs, Is.EqualTo(Enumerable.Range(0, 5)));
    }

    [Test]
    public void Measure_AnEmptyPieceOfCode_ReturnsExactlyZero()
    {
        var allocated = Allocation.Measure(warmUpRuns: 1_000, measuredRuns: 10_000, static _ => { });

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void Measure_CodeThatAllocatesNothing_ReturnsExactlyZero()
    {
        var totals = new long[16];

        var allocated = Allocation.Measure(
            warmUpRuns: 1_000, measuredRuns: 10_000, run => totals[run % totals.Length] += run);

        Assert.That(allocated, Is.Zero);
        Assert.That(totals.Sum(), Is.EqualTo(SumOfRunNumbersBelowElevenThousand));
    }

    [TestCase(1_000, TestName = "{m}(the first)")]
    [TestCase(6_000, TestName = "{m}(one in the middle)")]
    [TestCase(10_999, TestName = "{m}(the last)")]
    public void Measure_OneSmallObjectInOneOfTenThousandMeasuredRuns_ReturnsMoreThanZero(int allocatingRun)
    {
        object? kept = null;

        var allocated = Allocation.Measure(
            warmUpRuns: 1_000,
            measuredRuns: 10_000,
            run =>
            {
                if (run == allocatingRun)
                {
                    kept = new object();
                }
            });

        Assert.That(allocated, Is.Positive);
        Assert.That(kept, Is.Not.Null);
    }

    [Test]
    public void Measure_AnObjectInTheLastWarmUpRun_DoesNotCountIt()
    {
        object? kept = null;

        var allocated = Allocation.Measure(
            warmUpRuns: 1_000,
            measuredRuns: 10_000,
            run =>
            {
                if (run == 999)
                {
                    kept = new object();
                }
            });

        Assert.That(allocated, Is.Zero);
        Assert.That(kept, Is.Not.Null);
    }
}
