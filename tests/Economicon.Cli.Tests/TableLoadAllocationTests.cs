// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.DrivenHost;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a warmed frame of the <c>table-load</c> shape allocates, which is nothing, the frames that re-sort
/// the table among them (goal.md, <c>Performance</c>). The scenario itself allows no byte a frame, so a
/// stray allocation fails a bench pass; this test is the fast one that says so in seconds.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class TableLoadAllocationTests
{
    // A few frames of the full-size table: the shape allocates the same on frame 20 as on frame 10,000, and
    // the fast tier holds a test to a second. Measured frames sort every fourth frame, so the sorts, the
    // rebuilt cell text and the draw list all land inside the measured window.
    private const int WarmUpFrames = 8;
    private const int MeasuredFrames = 24;
    private const int SortEveryFrames = 4;

    [Test]
    public void Frame_AWarmedFrameOfTheTableLoadShapeWithTheOnesThatSortAmongThem_AllocatesNothing()
    {
        var load = new TableLoad(
            TimeProvider.System,
            TableLoadSize.Full,
            new FixedAdvanceFace(),
            WarmUpFrames,
            MeasuredFrames,
            SortEveryFrames);

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, RunAFrame);
        var counts = load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // That the frames really ran the work: every frame of the two windows, a sort every fourth of
            // them, and cell text read again where the moved values and the scrolling asked for it.
            Assert.That(counts["framesRun"], Is.EqualTo(WarmUpFrames + MeasuredFrames));
            Assert.That(counts["sortsRun"], Is.EqualTo((WarmUpFrames + MeasuredFrames) / SortEveryFrames));
            Assert.That(counts["cellTextsRebuilt"], Is.GreaterThan(0));
            Assert.That(counts["rowsLaidOut"], Is.EqualTo(TableLoadSize.Full.VisibleRows));
        });

        void RunAFrame(int number)
        {
            load.BeforeFrame(number);
            load.RunFrame(number);
        }
    }
}
