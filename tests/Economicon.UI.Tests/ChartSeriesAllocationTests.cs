// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a series costs the heap on the frame path: a point arrives and the plot is reduced every frame
/// while the chart is on screen, and a collection in the middle of that is a hitch the player sees.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ChartSeriesAllocationTests
{
    private const int Capacity = 10_000;
    private const int Columns = 240;
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 2_000;

    private ChartSeries _series = null!;
    private ChartPoint[] _into = null!;

    [SetUp]
    public void SetUp()
    {
        _series = new ChartSeries(Capacity, Columns);
        _into = new ChartPoint[2 * Columns];
        for (var tick = 0L; tick < Capacity; tick++)
        {
            _series.Append(tick, (tick * 37) % 101);
        }
    }

    [Test]
    public void AppendAndReduce_OnAFullRing_AllocatesNothing()
    {
        var tick = (long)Capacity;
        var drawn = 0;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ =>
        {
            _series.Append(tick++, (tick * 37) % 101);
            drawn = _series.Reduce(_into);
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(drawn, Is.GreaterThan(0), "the measured frames drew the series");
        });
    }

    [Test]
    public void Append_OnAFullRingWhileNewMaximaKeepArriving_AllocatesNothing()
    {
        // A series that keeps setting a new highest value rescales the chart's value axis; the ring itself
        // must still not reach the heap for it.
        var tick = (long)Capacity;
        var value = 0d;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ =>
        {
            _series.Append(tick++, value++);
            _series.Reduce(_into);
        });

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void AppendIfNewer_APublicationOfferedOverSeveralFrames_AllocatesNothing()
    {
        // What a screen really does: every frame offers the publication it is drawing, and the frame between
        // two publications offers the one the series already holds, which records nothing.
        var recorded = 0;
        var left = 0;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
        {
            if (_series.AppendIfNewer(Capacity + (frame / 2), (frame * 37) % 101))
            {
                recorded++;
            }
            else
            {
                left++;
            }

            _series.Reduce(_into);
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(recorded, Is.EqualTo((WarmUpFrames + MeasuredFrames) / 2), "a publication every other frame");
            Assert.That(left, Is.EqualTo((WarmUpFrames + MeasuredFrames) / 2), "the frames that offered one it already held");
        });
    }
}
