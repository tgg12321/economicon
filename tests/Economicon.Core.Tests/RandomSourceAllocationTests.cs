// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class RandomSourceAllocationTests
{
    private const int WarmUpRuns = 1_000;
    private const int MeasuredRuns = 100_000;

    private readonly WorldSeed _seed = new(99);
    private readonly NamespacedId _system = new("engine:rng-draws");

    private ulong _sum;
    private long _rangeSum;
    private long _fractionSteps;

    // The shape the whole goal's budget is written for: a million entities a tick, each with a source derived
    // for it alone. A source is a value and a draw is arithmetic, so neither may put a byte on the heap - one
    // would be a collection, and a collection is a hitch.
    [Test]
    public void ForEntity_AndTheDrawsFromIt_AfterWarmUpAllocateNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, DrawTwiceForAnEntity);

        Assert.That(allocated, Is.Zero);
        Assert.That(_sum, Is.Not.Zero);
    }

    [Test]
    public void ForChunk_AndTheDrawsFromIt_AfterWarmUpAllocateNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, DrawTwiceForAChunk);

        Assert.That(allocated, Is.Zero);
        Assert.That(_sum, Is.Not.Zero);
    }

    // The range draw holds a 128-bit product and may draw a second word; neither may put a byte on the heap.
    // The wide span is the one that makes the method redraw for about half of all keys, so the measured runs
    // cover both the one-word path and the redraw.
    [TestCase(1L, 7L)]
    [TestCase(long.MinValue, 1L)]
    public void NextLong_AfterWarmUpAllocatesNothing(long minimum, long maximum)
    {
        // The draws are folded with xor rather than added: over the wide span a sum would leave the range a
        // long holds, and what the fold is for is only to stop the draw being optimised away.
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
        {
            var source = RandomSource.ForEntity(_seed, _system, entity: run, tick: 1_000);
            _rangeSum ^= source.NextLong(minimum, maximum);
        });

        Assert.That(allocated, Is.Zero);
        Assert.That(_rangeSum, Is.Not.Zero);
    }

    // The fraction draw is a shift and a struct of one long: a Fixed64 that was boxed on its way out would
    // allocate once per entity per tick, which is the hitch this test exists to catch.
    [Test]
    public void NextFraction_AfterWarmUpAllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run =>
        {
            var source = RandomSource.ForEntity(_seed, _system, entity: run, tick: 1_000);
            _fractionSteps += source.NextFraction().Raw;
        });

        Assert.That(allocated, Is.Zero);
        Assert.That(_fractionSteps, Is.Not.Zero);
    }

    private void DrawTwiceForAnEntity(int run)
    {
        var source = RandomSource.ForEntity(_seed, _system, entity: run, tick: 1_000);
        _sum += source.NextBits() + source.NextBits();
    }

    private void DrawTwiceForAChunk(int run)
    {
        var source = RandomSource.ForChunk(_seed, _system, chunk: run, tick: 1_000);
        _sum += source.NextBits() + source.NextBits();
    }
}
