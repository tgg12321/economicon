// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a bar chart answers the pointer with: the exact value of the bar under it, in the note the screen
/// gave the chart (work/m5-charts/plan.json, T8).
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class BarChartTooltipTests
{
    private const int PixelSize = 2;
    private const int ScreenWidth = 320;
    private const int ScreenHeight = 180;
    private const int Delay = 100;
    private const int WidestLine = 200;
    private const int Bars = 24;
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 200;

    /// <summary>What the bars are painted, which nothing else of the chart is painted.</summary>
    private static readonly Rgba Ink = new(200, 200, 0, 255);

    private static readonly ChartStyle Style = ChartStyle.Neutral with
    {
        ValueGutter = 40,
        TickGutter = 14,
        BarGap = 1,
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

    private BarChartWidget _chart = null!;
    private TooltipWidget _note = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private int _widget;

    /// <summary>The leftmost pixel of the plot, which is the box inside the value gutter.</summary>
    private static int PlotLeft => Style.ValueGutter;

    [SetUp]
    public void SetUp()
    {
        _chart = new BarChartWidget(new FixedAdvanceFontFace(), PixelSize) { Style = Style };
        _chart.Show(Values(), Ink);
        _note = ANote();
        _chart.Note = _note;

        _tree = new WidgetTree();
        _tree.Restyle(Themes.Resolved(NoteStyle));
        _widget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.BarChart),
            new WidgetLayout { Width = ScreenWidth, Height = ScreenHeight },
            _chart);
        _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Tooltip), new WidgetLayout(), _note);
        _list = new UiDrawList(
            new DrawQuad[256],
            new DrawGlyphRun[64],
            new LaidOutGlyph[4096],
            new DrawPolyline[2],
            new Vector2[8]);
        _tree.LayOut(ScreenWidth, ScreenHeight);

        // The pointer points at the chart of the frame before it, so the chart has drawn one already.
        WriteAFrame();
    }

    [Test]
    public void ReportPointer_ThePointerOverTheFirstBar_NotesThatBarsValue()
    {
        Point(PlotLeft, 0);

        Assert.That(_note.Text.Text, Is.EqualTo("0.5"));
    }

    [Test]
    public void ReportPointer_ThePointerOverTheLastBar_NotesThatBarsValue()
    {
        Point(ScreenWidth - 1, 0);

        Assert.That(_note.Text.Text, Is.EqualTo("23.5"));
    }

    [Test]
    public void ReportPointer_ThePointerMovedFromOneBarToAnother_NotesTheNewValue()
    {
        Point(PlotLeft, 0);

        Point(ScreenWidth - 1, 1);

        Assert.That(_note.Text.Text, Is.EqualTo("23.5"));
    }

    [Test]
    public void ReportPointer_AnotherListOfValuesUnderTheSameBar_NotesTheNewValue()
    {
        Point(PlotLeft, 0);

        _chart.Show([99.5, 1, 2], Ink);
        Point(PlotLeft, 1);

        Assert.That(_note.Text.Text, Is.EqualTo("99.5"));
    }

    [Test]
    public void WriteDrawList_TheFrameBegunAfterThePointerMoved_DrawsTheNoteOfTheNewBar()
    {
        Point(PlotLeft, 0);
        Point(PlotLeft, Delay);
        WriteAFrame();

        Assert.Multiple(() =>
        {
            Assert.That(NoteDrawnInTheFrame(), Is.True);
            Assert.That(_note.Text.Text, Is.EqualTo("0.5"));
        });
    }

    [Test]
    public void WriteDrawList_TheNoteOpenOverTheChart_SortsItAndItsTextOverTheChartsBars()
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
                TheBars(),
                Has.All.Property(nameof(DrawQuad.SortKey)).EqualTo(UiDrawList.TheScreen),
                "the bars are part of the screen, so the note is drawn over them");
        });
    }

    [Test]
    public void TakesPointer_ABarChartWithNoNoteOfItsOwn_LeavesThePointerToWhatIsBehindIt()
    {
        _chart.Note = null;

        Assert.That(_tree.TakesPointer(_widget), Is.False);
    }

    [Test]
    public void TakesPointer_ABarChartWithANoteAndABarDrawn_AnswersThePointer() =>
        Assert.That(_tree.TakesPointer(_widget), Is.True);

    [Test]
    public void ReportPointer_ThePointerRestingOnTheSameBar_AllocatesNothing()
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

    /// <summary>A value a bar, each a half above its own number, so no two bars read alike.</summary>
    private static double[] Values()
    {
        var values = new double[Bars];
        for (var bar = 0; bar < Bars; bar++)
        {
            values[bar] = bar + 0.5;
        }

        return values;
    }

    [Test]
    public void ReportPointer_AChartLaidOutWiderThanItHasDrawnYet_NotesAReadingItHasDrawn()
    {
        _tree.SetLayout(
            _widget, new WidgetLayout { Width = ScreenWidth * 2, Height = ScreenHeight });
        _tree.LayOut(ScreenWidth * 2, ScreenHeight);

        Point((ScreenWidth * 2) - 1, 0);

        Assert.That(_note.Text.Text, Is.EqualTo("23.5"));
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

    /// <summary>The quads of the chart's own bars in the frame last written.</summary>
    private DrawQuad[] TheBars() =>
        _list.Quads.ToArray().Where(quad => quad.Tint == Ink).ToArray();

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
