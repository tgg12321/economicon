// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What a bisect of two runs costs, pinned exactly: one playback of each run and no other, each played no
/// further than the tick they part ways at, whatever the run's length and wherever in a checkpoint interval
/// that tick falls. The counts are the same on every machine, so they are asserted as numbers and not as a
/// budget: a machine that re-simulated differently fails here.
/// </summary>
[TestFixture]
internal sealed class BisectCountTests
{
    // The whole cost of a bisect: the first run's playback and the second's.
    private const int OneOfEachRun = 2;

    private const int ShortTicks = 300;
    private const long ShortPlantedTick = 137;
    private const int LongTicks = 10_000;

    private static readonly StateLimits Limits = StateLimits.Of(defaultPageSize: 20, largestPageSize: 100);

    /// <summary>
    /// The ticks of the goal's count: the first tick of a run, the tick before a checkpoint, a checkpoint
    /// tick, the tick after one, a tick deep inside an interval, and the last tick of the run.
    /// </summary>
    private static long[] ThePartingTicks => [1, 99, 100, 101, 5_037, 9_999];

    [Test]
    public void Between_TwoShortRunsThatPartWays_PlaysEachRunOnceAndNoFurtherThanThatTick()
    {
        var counts = TheCountsOf(ShortTicks, ShortPlantedTick);

        Assert.Multiple(() =>
        {
            Assert.That(counts.ReSimulations, Is.EqualTo(OneOfEachRun));
            Assert.That(counts.FirstTicks, Is.EqualTo(ShortPlantedTick + 1));
            Assert.That(counts.SecondTicks, Is.EqualTo(ShortPlantedTick + 1));
        });
    }

    [Test]
    [TestCaseSource(nameof(ThePartingTicks))]
    [Category("Slow")]
    public void Between_TwoLongRunsThatPartWays_PlaysEachRunOnceAndNoFurtherThanThatTick(long partedAt)
    {
        var counts = TheCountsOf(LongTicks, partedAt);

        Assert.Multiple(() =>
        {
            Assert.That(counts.ReSimulations, Is.EqualTo(OneOfEachRun), "one playback of each run and no other");
            Assert.That(
                counts.FirstTicks,
                Is.EqualTo(partedAt + 1),
                "the first run was played to the parting tick and no further");
            Assert.That(
                counts.SecondTicks,
                Is.EqualTo(partedAt + 1),
                "the second run was played to the parting tick and no further");
        });
    }

    // Two runs of the same length, one of which plants one more in the demo's ledger at the given tick, as the
    // bisect reports them: the tick they part ways at, and what finding it cost.
    private static RunDivergence TheCountsOf(int ticks, long partedAt)
    {
        var quiet = CoreLoadRuns.ReplayOf(ticks);
        var planted = CoreLoadRuns.ReplayOf(ticks, partedAt);
        using var quietHost = new SnapshotHost();
        using var plantedHost = new SnapshotHost();

        var diverged = RunDivergence.Between(
            quiet,
            planted,
            CoreLoadRuns.TheLoadAndTheDemo,
            RecordedRuns.HostOf(quietHost),
            RecordedRuns.HostOf(plantedHost),
            StatePage.Of(Limits, from: 0, limit: null));

        Assert.That(diverged.Tick, Is.EqualTo(partedAt), "the runs part ways where the plant was made");
        return diverged;
    }
}
