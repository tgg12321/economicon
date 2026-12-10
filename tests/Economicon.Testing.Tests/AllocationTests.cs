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

    // With no measured run the answer would be 0, the passing one, for code that was never run.
    [TestCase(0)]
    [TestCase(-1)]
    public void Measure_NoMeasuredRun_ThrowsNamingMeasuredRuns(int measuredRuns)
    {
        Assert.That(
            () => Allocation.Measure(warmUpRuns: 1, measuredRuns, static _ => { }),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("measuredRuns"));
    }

    // With no warm-up run the one-off work of a first run (a type's static fields, say) reads as an
    // allocation of the measured code: 88 B in work/m1-measurement/progress.md, T2.
    [TestCase(0)]
    [TestCase(-1)]
    public void Measure_NoWarmUpRun_ThrowsNamingWarmUpRuns(int warmUpRuns)
    {
        Assert.That(
            () => Allocation.Measure(warmUpRuns, measuredRuns: 1, static _ => { }),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("warmUpRuns"));
    }

    [Test]
    public void Measure_NoCode_ThrowsNamingRun()
    {
        Assert.That(
            () => Allocation.Measure(warmUpRuns: 1, measuredRuns: 1, run: null!),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("run"));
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

    // A tick that hands work to a job pool allocates on threads whose count only they can read, so the
    // caller hands in a reading of them: the helper answers what the measured runs added to it, beside the
    // bytes of the thread it ran them on.
    [Test]
    public void MeasureEveryThread_BytesCountedOnOtherThreads_AnswersThemBesideTheCallingThreads()
    {
        var onOtherThreads = 0L;
        object? kept = null;

        var allocated = Allocation.MeasureEveryThread(
            warmUpRuns: 10,
            measuredRuns: 100,
            _ =>
            {
                onOtherThreads += 64;
                kept = new object();
            },
            () => onOtherThreads);

        Assert.That(allocated.OnOtherThreads, Is.EqualTo(100 * 64));
        Assert.That(allocated.OnTheCallingThread, Is.Positive);
        Assert.That(kept, Is.Not.Null);
    }

    [Test]
    public void MeasureEveryThread_BytesOnOtherThreadsInTheWarmUpRunsAlone_CountsNoneOfThem()
    {
        var onOtherThreads = 0L;

        var allocated = Allocation.MeasureEveryThread(
            warmUpRuns: 10,
            measuredRuns: 100,
            run =>
            {
                if (run < 10)
                {
                    onOtherThreads += 64;
                }
            },
            () => onOtherThreads);

        Assert.That(allocated.OnOtherThreads, Is.Zero);
        Assert.That(allocated.OnTheCallingThread, Is.Zero);
    }

    [Test]
    public void MeasureEveryThread_NoReadingOfTheOtherThreads_ThrowsNamingIt()
    {
        Assert.That(
            () => Allocation.MeasureEveryThread(
                warmUpRuns: 1, measuredRuns: 1, static _ => { }, onOtherThreads: null!),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("onOtherThreads"));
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
