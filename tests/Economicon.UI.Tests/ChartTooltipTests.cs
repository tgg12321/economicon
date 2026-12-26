// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a chart answers the pointer with: the note it fills with the exact reading under the pointer, opened
/// and placed by the tooltip kind the engine already has, in the frame begun after the pointer moved
/// (work/m5-charts/plan.json, T8).
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ChartTooltipTests
{
    private const int PixelSize = 2;
    private const int ScreenWidth = 320;
    private const int ScreenHeight = 180;
    private const int Delay = 100;
    private const int WidestLine = 200;

    /// <summary>The history both charts show: a reading a tick, ten times the tick.</summary>
    private const int Points = 24;

    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 200;

    private static readonly ChartStyle Style = ChartStyle.Neutral with
    {
        ValueGutter = 40,
        TickGutter = 14,
        TargetTicks = 2,
    };

    /// <summary>
    /// A style for the tooltip kind setting the two colours the note draws by and how long it waits, loaded
    /// as a pack's own styles are, so a note drawn in the wrong colour or opened at the wrong moment shows.
    /// </summary>
    private static readonly string NoteStyle = Themes.Style(
        WidgetTree.Tooltip,
        $$"""
        "background": "#010101",
        "foreground": "#020202",
        "delay": { "milliseconds": {{Delay}} }
        """);

    private static readonly Rgba NoteBackground = new(1, 1, 1, 255);
    private static readonly Rgba NoteInk = new(2, 2, 2, 255);

    private LineChartWidget _chart = null!;
    private ChartSeries _series = null!;
    private TooltipWidget _note = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private int _widget;

    /// <summary>The leftmost pixel of the plot, which is the box inside the value gutter.</summary>
    private static int PlotLeft => Style.ValueGutter;

    [SetUp]
    public void SetUp()
    {
        _chart = new LineChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
        _series = new ChartSeries(Points, ScreenWidth);
        for (var tick = 0L; tick < Points; tick++)
        {
            _series.Append(tick, tick * 10);
        }

        _chart.Add(_series, new Rgba(200, 0, 0, 255));
        _note = ANote();
        _chart.Note = _note;

        _tree = new WidgetTree();
        _tree.Restyle(Themes.Resolved(NoteStyle));
        _widget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.LineChart),
            new WidgetLayout { Width = ScreenWidth, Height = ScreenHeight },
            _chart);
        _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Tooltip), new WidgetLayout(), _note);
        _list = new UiDrawList(
            new DrawQuad[64],
            new DrawGlyphRun[64],
            new LaidOutGlyph[4096],
            new DrawPolyline[2],
            new Vector2[4 * ScreenWidth]);
        _tree.LayOut(ScreenWidth, ScreenHeight);

        // The pointer points at the chart of the frame before it, so the chart has drawn one already.
        WriteAFrame();
    }

    [Test]
    public void ReportPointer_ThePointerAtThePlotsLeftEdge_NotesTheOldestPointHeld()
    {
        Point(PlotLeft, 0);

        Assert.That(_note.Text.Text, Is.EqualTo("0: 0"));
    }

    [Test]
    public void ReportPointer_ThePointerAtThePlotsRightEdge_NotesTheNewestPointHeld()
    {
        Point(ScreenWidth - 1, 0);

        Assert.That(_note.Text.Text, Is.EqualTo("23: 230"));
    }

    [Test]
    public void ReportPointer_ThePointerMovedAcrossThePlot_NotesTheNewReadingEachTime()
    {
        Point(PlotLeft, 0);
        var first = _note.Text.Text;

        Point(ScreenWidth - 1, 1);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo("0: 0"));
            Assert.That(_note.Text.Text, Is.EqualTo("23: 230"));
        });
    }

    [Test]
    public void ReportPointer_ThePointerOverAChartOfTwoSeries_NotesOneReadingEachOnItsOwnLine()
    {
        var second = new ChartSeries(Points, ScreenWidth);
        for (var tick = 0L; tick < Points; tick++)
        {
            second.Append(tick, -tick);
        }

        _chart.Add(second, new Rgba(0, 200, 0, 255));
        WriteAFrame();

        Point(PlotLeft, 0);

        Assert.That(_note.Text.Text, Is.EqualTo("0: 0\n0: 0"));
    }

    [Test]
    public void ReportPointer_ThePointerBesideTheChart_LeavesTheNoteAsItWas()
    {
        Point(PlotLeft, 0);

        _tree.ReportThePointerLeft();

        Assert.That(_note.IsOpen(_tree, Delay), Is.False, "a note of a chart nothing points at is closed");
    }

    [Test]
    public void WriteDrawList_TheFrameBegunAfterThePointerMoved_DrawsTheNoteOfTheNewReading()
    {
        Point(PlotLeft, 0);
        Point(PlotLeft, Delay);
        WriteAFrame();
        var atTheLeft = NoteDrawnInTheFrame();

        Point(ScreenWidth - 1, Delay + 1);
        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(atTheLeft, Is.True, "the note was drawn once the pointer had rested the delay out");
            Assert.That(NoteDrawnInTheFrame(), Is.True);
            Assert.That(_note.Text.Text, Is.EqualTo("23: 230"), "the reading the pointer moved to");
        });
    }

    [Test]
    public void WriteDrawList_TheNoteOpenOverTheChart_SortsItAndItsTextOverTheChartsSeries()
    {
        Point(PlotLeft, 0);
        Point(PlotLeft, Delay);

        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(NoteDrawnInTheFrame(), Is.True, "the note the pointer rested for");
            Assert.That(
                TheNotesBacking().SortKey,
                Is.EqualTo(UiDrawList.OverTheWholeFrame),
                "the note's own quad sorts over everything the screen drew");
            Assert.That(TheNotesText().SortKey, Is.EqualTo(UiDrawList.OverTheWholeFrame));
            Assert.That(
                _list.Polylines[0].SortKey,
                Is.EqualTo(UiDrawList.TheScreen),
                "the series is part of the screen, so the note is drawn over it");
        });
    }

    [Test]
    public void WriteDrawList_ThePointerRestingLessThanTheDelay_DrawsNoNoteYet()
    {
        Point(PlotLeft, 0);
        Point(PlotLeft, Delay - 1);

        WriteAFrame();

        Assert.That(NoteDrawnInTheFrame(), Is.False);
    }

    [Test]
    public void TakesPointer_AChartWithNoNoteOfItsOwn_LeavesThePointerToWhatIsBehindIt()
    {
        _chart.Note = null;

        Assert.That(_tree.TakesPointer(_widget), Is.False);
    }

    [Test]
    public void TakesPointer_AChartThatHasDrawnNoPointYet_LeavesThePointerToWhatIsBehindIt()
    {
        var empty = new LineChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
        empty.Note = ANote();
        var tree = new WidgetTree();
        var widget = tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.LineChart),
            new WidgetLayout { Width = ScreenWidth, Height = ScreenHeight },
            empty);
        tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.That(tree.TakesPointer(widget), Is.False);
    }

    [Test]
    public void TakesPointer_AChartWithANoteAndAPointDrawn_AnswersThePointer() =>
        Assert.That(_tree.TakesPointer(_widget), Is.True);

    [Test]
    public void ReportPointer_ThePointerRestingOnTheSameReading_AllocatesNothing()
    {
        var at = PlotLeft + 1;
        var milliseconds = 0L;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ =>
        {
            Point(at, ++milliseconds);
            _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
            _tree.WriteDrawList(_list);
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_note.IsOpen(_tree, Delay), Is.True, "the measured frames drew the note");
        });
    }

    [Test]
    public void ReportPointer_AChartLaidOutWiderThanItHasDrawnYet_NotesAReadingItHasDrawn()
    {
        _tree.SetLayout(
            _widget, new WidgetLayout { Width = ScreenWidth * 2, Height = ScreenHeight });
        _tree.LayOut(ScreenWidth * 2, ScreenHeight);

        Point((ScreenWidth * 2) - 1, 0);

        Assert.That(_note.Text.Text, Is.EqualTo("23: 230"));
    }

    private static TooltipWidget ANote() =>
        new(string.Empty, new FixedAdvanceFontFace(), PixelSize, WidestLine, new Padding(2, 1, 2, 1));

    private void Point(int x, long atMilliseconds) =>
        _tree.ReportPointer(
            new PointerFrame(x, ScreenHeight / 2) { AtMilliseconds = atMilliseconds });

    private void WriteAFrame()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight));
        _tree.WriteDrawList(_list);
    }

    /// <summary>The note's own quad in the frame last written, which only an open note writes.</summary>
    private DrawQuad TheNotesBacking() =>
        _list.Quads.ToArray().Single(quad => quad.Tint == NoteBackground);

    /// <summary>The run of the note's own text in the frame last written.</summary>
    private DrawGlyphRun TheNotesText() =>
        _list.GlyphRuns.ToArray().Single(run => run.Tint == NoteInk);

    /// <summary>Whether the frame last written holds the note's own quad, which only an open note writes.</summary>
    private bool NoteDrawnInTheFrame()
    {
        foreach (var quad in _list.Quads)
        {
            if (quad.Rectangle == _note.Box && quad.Tint == NoteBackground)
            {
                return true;
            }
        }

        return false;
    }
}
