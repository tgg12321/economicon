// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Testing;
using Economicon.UI;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// What a frame of the mod's own line costs the heap: the floor's warmths are shown again and the whole
/// spark is written into the draw list every frame, and a collection in the middle of that is a hitch the
/// player sees (work/m5-charts/plan.json, T11). A mod's widget kind is held to the same budget as the
/// engine's own.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class WarmthSparkAllocationTests
{
    private const int Cells = 64;
    private const int LineWidth = 2;
    private const int ScreenWidth = 320;
    private const int ScreenHeight = 180;
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 500;

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private WarmthSpark _spark = null!;
    private long[] _warmths = null!;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree(WarmthBarType.RegisteredBesideTheEngineKinds());
        _spark = new WarmthSpark(Cells, LineWidth);
        _tree.Add(
            WidgetTree.Root, _tree.KindFor(WarmthSparkType.Kind), new WidgetLayout { Grow = 1 }, _spark);
        _list = new UiDrawList(
            new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[8], new DrawPolyline[4], new Vector2[256]);

        _warmths = new long[Cells];
        for (var cell = 0; cell < Cells; cell++)
        {
            _warmths[cell] = (cell * 37) % 101;
        }

        _tree.LayOut(ScreenWidth, ScreenHeight);
    }

    [Test]
    public void WriteDrawList_TheModsLineOverAWholeFloor_AllocatesNothing()
    {
        // Warmths that keep rising move the lowest and the highest the spark maps between every frame, so
        // the whole mapping is worked out again from scratch and nothing of it may reach the heap.
        var warmth = 0L;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ =>
        {
            for (var cell = 0; cell < Cells; cell++)
            {
                _warmths[cell] = warmth++;
            }

            _spark.Show(_warmths);
            _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
            _tree.WriteDrawList(_list, WidgetLooks.Neutral);
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_list.Polylines.Length, Is.EqualTo(1), "the measured frames drew the mod's line");
            Assert.That(_list.Polylines[0].PointCount, Is.EqualTo(Cells));
        });
    }
}
