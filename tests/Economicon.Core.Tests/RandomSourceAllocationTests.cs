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
