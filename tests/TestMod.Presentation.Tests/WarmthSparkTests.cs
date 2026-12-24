// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.UI;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The widget kind the stand-in presentation mod registers to draw a line of its own (goal.md
/// *Moddability*): a spark of the floor's warmth, cell by cell, with no axis and no label on it. The mod
/// reaches the tree, the registry and the draw list's line through the engine's public API alone, so the line
/// here is a mod's own, written by the mod's own code. No window and no GPU: the draw list is what a frame
/// hands the renderer.
/// </summary>
[TestFixture]
public class WarmthSparkTests
{
    private const int ScreenWidth = 40;
    private const int ScreenHeight = 20;

    /// <summary>How many cells of floor the spark is built for, which is its point buffer's length.</summary>
    private const int Cells = 8;

    /// <summary>How wide the mod draws its line, in pixels of the target.</summary>
    private const float LineWidth = 2;

    /// <summary>A container shorter than the spark in it, so what it shows cuts the line.</summary>
    private const int ContainerHeight = 8;

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private WarmthSpark _spark = null!;
    private int _widget;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree(WarmthBarType.RegisteredBesideTheEngineKinds());
        _spark = new WarmthSpark(Cells, LineWidth);
        _widget = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WarmthSparkType.Kind), new WidgetLayout { Grow = 1 }, _spark);
        _list = new UiDrawList(
            new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[8], new DrawPolyline[4], new Vector2[64]);
    }

    [Test]
    public void KindFor_TheModsOwnLineKind_AnswersItBesideTheEnginesOwnKinds()
    {
        var chart = _tree.KindFor(WidgetTree.LineChart);
        var spark = _tree.KindFor(WarmthSparkType.Kind);

        Assert.Multiple(() =>
        {
            Assert.That(spark, Is.Not.EqualTo(chart));
            Assert.That(_tree.IdOfKind(spark), Is.EqualTo(WarmthSparkType.Kind));
            Assert.That(_tree.KindOf(_widget), Is.EqualTo(spark));
        });
    }

    [Test]
    public void WriteDrawList_WarmthAcrossTheFloor_DrawsOneLineInTheModsOwnColourAndWidth()
    {
        _spark.Show([0, 5, 10]);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Polylines.Length, Is.EqualTo(1));
            Assert.That(_list.Polylines[0].PointCount, Is.EqualTo(3));
            Assert.That(_list.Polylines[0].Width, Is.EqualTo(LineWidth));
            Assert.That(_list.Polylines[0].Tint, Is.EqualTo(WarmthSpark.Line));
        });
    }

    [Test]
    public void WriteDrawList_WarmthRisingAcrossTheFloor_PutsItsPointsAcrossTheWidgetsPixelsColdestLowest()
    {
        _spark.Show([0, 5, 10]);

        Draw();

        // The box is the whole screen at scale one: three readings spread across its width, the coldest on
        // its bottom row of pixels and the warmest on its top.
        var box = _tree.PixelRectangleOf(_widget);
        Assert.That(
            _list.LinePoints.ToArray(),
            Is.EqualTo(new[]
            {
                new Vector2(box.X, box.Y + box.Height - 1),
                new Vector2(box.X + ((box.Width - 1) / 2f), box.Y + ((box.Height - 1) / 2f)),
                new Vector2(box.X + box.Width - 1, box.Y),
            }));
        TestContext.Out.WriteLine(TheLineAsText());
    }

    [Test]
    public void WriteDrawList_WarmthTheSameInEveryCell_DrawsTheLineFlatAcrossTheMiddle()
    {
        _spark.Show([7, 7, 7]);

        Draw();

        var box = _tree.PixelRectangleOf(_widget);
        var middle = box.Y + ((box.Height - 1) / 2f);
        Assert.That(_list.LinePoints.ToArray().Select(point => point.Y), Is.All.EqualTo(middle));
    }

    [Test]
    public void WriteDrawList_TheSparkOnTheScreen_DrawsItsLineUnderTheSameClipAsItsBacking()
    {
        _spark.Show([0, 5, 10]);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Polylines[0].Clip, Is.EqualTo(_list.Quads[0].Clip));
            Assert.That(
                _list.Clips[_list.Polylines[0].Clip],
                Is.EqualTo(_tree.ClipOf(_widget)),
                "a mod's line is cut to the area the tree gave it, as an engine chart's lines are");
        });
    }

    [Test]
    public void WriteDrawList_ASparkHalfOutOfAScrollContainer_CutsItsLineToWhatTheContainerShows()
    {
        _tree = new WidgetTree(WarmthBarType.RegisteredBesideTheEngineKinds());
        var container = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = ContainerHeight });
        _widget = _tree.Add(
            container,
            _tree.KindFor(WarmthSparkType.Kind),
            new WidgetLayout { Height = ScreenHeight },
            _spark);
        _spark.Show([0, 5, 10]);

        Draw();

        var clip = _list.Clips[_list.Polylines[0].Clip];
        Assert.Multiple(() =>
        {
            Assert.That(clip.Height, Is.EqualTo(ContainerHeight));
            Assert.That(
                _tree.RectangleOf(_widget).Height,
                Is.GreaterThan(clip.Height),
                "the spark reaches below what the container shows, so the line really is cut");
        });
    }

    [Test]
    public void WriteDrawList_FewerThanTwoReadings_DrawsTheBackingAndNoLineAtAll()
    {
        _spark.Show([7]);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads.Length, Is.EqualTo(1));
            Assert.That(_list.Polylines.Length, Is.Zero, "one reading is no line to draw");
        });
    }

    [Test]
    public void WriteDrawList_ADrawListWithNoRoomForTheLinesPoints_ThrowsNamingWhatTheSparkNeeds()
    {
        _spark.Show([0, 5, 10]);
        _list = new UiDrawList(
            new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[8], new DrawPolyline[4], new Vector2[2]);

        Assert.That(
            Draw,
            Throws.InvalidOperationException.With.Message.Contains(
                "needs 1 quad, 1 line and 3 line points"));
    }

    [Test]
    public void Show_MoreReadingsThanTheSparkWasBuiltFor_SaysSoRatherThanDrawingHalfOfThem()
    {
        Assert.That(
            () => _spark.Show(new long[Cells + 1]),
            Throws.ArgumentException.With.Message.Contains("8"));
    }

    // The line the mod drew, written out so it can be looked at and not only counted (visibility rule):
    // one row of characters a row of the widget's pixels, with a mark on every pixel a point landed on.
    private string TheLineAsText()
    {
        var box = _tree.PixelRectangleOf(_widget);
        var picture = new char[box.Height][];
        for (var row = 0; row < box.Height; row++)
        {
            picture[row] = new string('.', box.Width).ToCharArray();
        }

        foreach (var point in _list.LinePoints)
        {
            picture[(int)Math.Round(point.Y) - box.Y][(int)Math.Round(point.X) - box.X] = '#';
        }

        return string.Join(Environment.NewLine, picture.Select(row => new string(row)));
    }

    private void Draw()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, WidgetLooks.Neutral);
    }
}
