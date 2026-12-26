// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What each widget kind reports about its own widgets into a copy of the screen. Text and a box say where a
/// widget is; the state says what it is doing, and without it an agent would click a button already pressed,
/// type into a field whose caret it cannot see, or read an empty chart without knowing whether anything was
/// ever published into it. Every field is the kind's own answer, so a kind a mod registers reports through
/// the same call.
/// </summary>
[TestFixture]
internal sealed class ReportedStateTests
{
    private const int PixelSize = 2;
    private const int Screen = 200;
    private const int RowHeight = 20;
    private const int HeaderHeight = 10;
    private const int HeaderPadding = 2;
    private const long Frame = 3;

    private static readonly string[] TabHeaders = ["goods", "other"];
    private static readonly int[] TwoColumnWidths = [RowHeight, RowHeight];

    /// <summary>How wide a row of those two columns is, which is what the table reports a click lands in.</summary>
    private const int TheWidthOfARow = 2 * RowHeight;
    private static readonly object[] TwoRowsOfTwo = [new[] { "one", "two" }, new[] { "three", "four" }];
    private static readonly object[] TwoRowsOfOne = [new[] { "one", "three" }];

    private readonly ScreenCopy _copy = new();

    private WidgetTree _tree = null!;

    [SetUp]
    public void BuildTheScreen() => _tree = new WidgetTree();

    private static IFontFace Face => new FixedAdvanceFontFace();

    private static WidgetLayout Filling => new() { Grow = 1 };

    [Test]
    public void Take_AButton_ReportsWhetherItIsBeingPressedAndThatItHoldsItsWholeLabel()
    {
        var button = Added(WidgetTree.Button, new ButtonWidget("buy", Face, PixelSize));

        Assert.That(TheStateOf(button), Is.EqualTo("pressed=false labelFits=true"));
    }

    /// <summary>
    /// A button too small for its label says so, which is the one thing about a button a reader of the
    /// screen cannot work out from the tree: the width of a label is the font's answer and not the box's
    /// (work/idle-game-polish/goal.md, <i>Readable at a glance</i>).
    /// </summary>
    [Test]
    public void Take_AButtonTooSmallForItsLabel_ReportsThatItDoesNotHoldIt()
    {
        var widget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Width = RowHeight, Height = RowHeight },
            new ButtonWidget("buy every good there is", Face, PixelSize));
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        Assert.That(TheStateOf(widget), Is.EqualTo("pressed=false labelFits=false"));
    }

    [Test]
    public void Take_AButtonThePointerIsHoldingDown_ReportsItAsPressed()
    {
        var button = Added(WidgetTree.Button, new ButtonWidget("buy", Face, PixelSize));
        _tree.LayOut(Screen, Screen);
        _tree.ReportPointer(new PointerFrame(1, 1) { WentDown = true });
        _copy.Take(_tree, Frame);

        Assert.That(TheStateOf(button), Is.EqualTo("pressed=true labelFits=true"));
    }

    [Test]
    public void Take_ACheckboxThatIsOn_ReportsThatItIsChecked()
    {
        var checkbox = Added(
            WidgetTree.Checkbox, new CheckboxWidget("freezing", Face, PixelSize) { Checked = true });

        Assert.That(TheStateOf(checkbox), Is.EqualTo("checked=true"));
    }

    [Test]
    public void Take_ATextFieldWithASelection_ReportsItsCaretBothEndsOfTheSelectionAndThatNothingIsRefused()
    {
        var field = new TextFieldWidget(Face, PixelSize);
        field.Editable.Show("goods");
        field.Editable.Move(CaretStep.ToTheEnd, extendingTheSelection: false);
        field.Editable.Move(CaretStep.Left, extendingTheSelection: true);
        var widget = Added(WidgetTree.TextField, field);

        Assert.That(TheStateOf(widget), Is.EqualTo("caret=4 selectionFrom=4 selectionTo=5 refused=false"));
    }

    [Test]
    public void Take_ATableWithARowPicked_ReportsThatRowOfItsSourceAndHowManyRowsItHolds()
    {
        var table = new TableWidget(
            new WrittenRows(TwoRowsOfTwo), TwoColumnWidths, RowHeight, Face, PixelSize);
        table.Select(1);
        var widget = Added(WidgetTree.Table, table);

        Assert.That(
            TheStateOf(widget),
            Is.EqualTo(
                "selectedRow=1 rowCount=2 scrollOffset=0 sortedColumn=-1 sortedDirection=ascending"
                + $" firstRowShown=0 firstRowXInPixels=0 firstRowYInPixels=0"
                + $" rowWidthInPixels={TheWidthOfARow} rowHeightInPixels={RowHeight}"));
    }

    [Test]
    public void Take_ATableSortedByItsSecondColumnLargestFirst_ReportsThatColumnAndThatDirection()
    {
        var table = new TableWidget(
            new WrittenRows(TwoRowsOfTwo), TwoColumnWidths, RowHeight, Face, PixelSize);
        table.SortBy(1, SortDirection.Descending);
        var widget = Added(WidgetTree.Table, table);

        Assert.That(
            TheStateOf(widget),
            Is.EqualTo(
                "selectedRow=-1 rowCount=2 scrollOffset=0 sortedColumn=1 sortedDirection=descending"
                + $" firstRowShown=0 firstRowXInPixels=0 firstRowYInPixels=0"
                + $" rowWidthInPixels={TheWidthOfARow} rowHeightInPixels={RowHeight}"));
    }

    [Test]
    public void Take_AListWithNoRowPicked_ReportsThatNoneIsPickedAndHowManyRowsItHolds()
    {
        var widget = Added(
            WidgetTree.List, new ListWidget(new WrittenRows(TwoRowsOfOne), RowHeight, Face, PixelSize));

        Assert.That(TheStateOf(widget), Is.EqualTo("selectedRow=-1 rowCount=2 scrollOffset=0"));
    }

    [Test]
    public void Take_AScrollContainerHoldingMoreThanItShows_ReportsWhereItIsScrolledAndHowFarItCanGo()
    {
        var scroll = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = RowHeight });
        _tree.Add(scroll, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 3 * RowHeight });
        _tree.ScrollTo(scroll, RowHeight);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        Assert.That(TheStateOf(scroll), Is.EqualTo("scrollOffset=20 scrollLimit=40"));
    }

    [Test]
    public void Take_TabsWithTheSecondTabChosen_ReportsWhichTabIsChosenAndHowManyThereAre()
    {
        var tabs = new TabsWidget(TabHeaders, HeaderHeight, HeaderPadding, Face, PixelSize) { Chosen = 1 };
        var widget = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Tabs), Filling, tabs);
        _tree.Add(widget, _tree.KindFor(WidgetTree.Row), Filling);
        _tree.Add(widget, _tree.KindFor(WidgetTree.Row), Filling);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        Assert.That(TheStateOf(widget), Is.EqualTo("chosen=1 tabCount=2"));
    }

    [Test]
    public void Take_ALineChartHoldingPointsItHasNotDrawnYet_ReportsItsPointsAndAnAxisOverNothing()
    {
        var chart = new LineChartWidget(Face, PixelSize);
        var series = new ChartSeries(capacity: 8, plotColumns: 8);
        series.Append(tick: 1, value: 2);
        series.Append(tick: 2, value: 4);
        chart.Add(series, new Economicon.Render.Rgba(255, 255, 255, 255));
        var widget = Added(WidgetTree.LineChart, chart);

        Assert.That(
            TheStateOf(widget),
            Is.EqualTo("series=1 points=2 lowest=0 highest=0 labels=0"),
            "a chart that has drawn no frame has worked out no axis to label");
    }

    /// <summary>
    /// The axis an agent reads a chart's values against: once a frame has drawn, the value axis's own ends
    /// and how many of its labels that frame had room for, so a chart can be read without a window
    /// (.claude/rules/visibility.md, <i>screens are data</i>).
    /// </summary>
    [Test]
    public void Take_ALineChartAFrameHasDrawn_ReportsTheEndsOfItsValueAxisAndTheLabelsItKept()
    {
        var chart = new LineChartWidget(Face, PixelSize);
        var series = new ChartSeries(capacity: 8, plotColumns: 8);
        series.Append(tick: 1, value: 2);
        series.Append(tick: 2, value: 4);
        chart.Add(series, new Economicon.Render.Rgba(255, 255, 255, 255));
        var widget = Added(WidgetTree.LineChart, chart);

        WriteAFrameAndCopyIt();

        Assert.That(
            TheStateOf(widget),
            Is.EqualTo("series=1 points=2 lowest=2 highest=4 labels=8"),
            "the ends of the value axis the frame drew, and the labels it had room for");
    }

    [Test]
    public void Take_ABarChartShowingValues_ReportsHowManyBarsItHolds()
    {
        var chart = new BarChartWidget(Face, PixelSize);
        chart.Show([1, 2, 3], new Economicon.Render.Rgba(255, 255, 255, 255));
        var widget = Added(WidgetTree.BarChart, chart);

        Assert.That(TheStateOf(widget), Is.EqualTo("bars=3"));
    }

    [Test]
    public void Take_AContainerTheTreeLaysOutItself_ReportsNoFieldsAtAll()
    {
        var row = Added(WidgetTree.Row, state: null);

        Assert.That(_copy.FieldCountOf(row), Is.Zero);
    }

    [Test]
    public void Take_ALabelNothingIsBoundTo_ReportsNoFieldsAtAll()
    {
        var label = Added(WidgetTree.Text, new TextWidget("goods", Face, PixelSize));

        Assert.That(_copy.FieldCountOf(label), Is.Zero);
    }

    [Test]
    public void Take_ATextWidgetShowingAViewModelsProperty_ReportsThePropertyItShows()
    {
        var view = new WarmthView();
        var text = new TextWidget(string.Empty, Face, PixelSize);
        new BoundValues<WarmthView>(view).Shows(text, "Place", view.Text);
        var widget = Added(WidgetTree.Text, text);

        Assert.That(TheStateOf(widget), Is.EqualTo("bound=Place"));
    }

    [Test]
    public void Take_ACheckboxShowingAViewModelsProperty_ReportsThePropertyItShows()
    {
        var view = new WarmthView();
        var checkbox = new CheckboxWidget("freezing", Face, PixelSize);
        new BoundValues<WarmthView>(view).Shows(checkbox, "Freezing", view.Truth);
        var widget = Added(WidgetTree.Checkbox, checkbox);

        Assert.That(TheStateOf(widget), Is.EqualTo("checked=false bound=Freezing"));
    }

    [Test]
    public void Take_AButtonGivingAViewModelsCommand_ReportsTheCommandItSubmits()
    {
        var view = new WarmthView();
        var widget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Height = RowHeight },
            new ButtonWidget("warm", Face, PixelSize));
        new BoundValues<WarmthView>(view).Gives(_tree, widget, "warm", view.Give);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        Assert.That(TheStateOf(widget), Is.EqualTo("pressed=false labelFits=true command=warm"));
    }

    [Test]
    public void Take_ACheckboxGivenACommand_ReportsNoCommandAndIsNotRefused()
    {
        var view = new WarmthView();
        var checkbox = new CheckboxWidget("warm", Face, PixelSize);
        var widget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Checkbox),
            new WidgetLayout { Height = RowHeight },
            checkbox);
        new BoundValues<WarmthView>(view).Gives(_tree, widget, "warm", view.Give);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        Assert.That(TheStateOf(widget), Is.EqualTo("checked=false"));
    }

    [Test]
    public void Take_AKindReportingMoreFieldsThanOneWidgetCarries_IsRefusedByTheIdOfThatKind()
    {
        var types = new WidgetTypes();
        var chatty = types.Register(new Economicon.Core.NamespacedId("testing:ui"), new ChattyType());
        var tree = new WidgetTree(types);
        tree.Add(WidgetTree.Root, chatty, new WidgetLayout { Height = RowHeight }, new object());
        tree.LayOut(Screen, Screen);

        var thrown = Assert.Throws<InvalidOperationException>(() => _copy.Take(tree, Frame));

        Assert.Multiple(() =>
        {
            Assert.That(thrown!.Message, Does.Contain("testing:chatty"));
            Assert.That(
                thrown.Message,
                Does.Contain(ScreenCopy.MostFieldsAKindReports.ToString(CultureInfo.InvariantCulture)));
            Assert.That(_copy.Count, Is.Zero, "a refused copy holds no half screen");
        });
    }

    // The widget added under the root, with the screen laid out and copied, so that each test reads the
    // fields of one kind and nothing else.
    private int Added(Economicon.Core.NamespacedId kind, object? state)
    {
        var widget = _tree.Add(
            WidgetTree.Root, _tree.KindFor(kind), new WidgetLayout { Height = RowHeight, Grow = 1 }, state);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);
        return widget;
    }

    // Every field one widget reported, as "name=value" in the order its kind wrote them, which is what the
    // screen's JSON carries. A reader of the copy, not of the tree.
    private string TheStateOf(int widget)
    {
        return Fields.Of(_copy, widget);
    }

    // One frame drawn and copied again, for the kinds whose state is what the last frame of them came to.
    private void WriteAFrameAndCopyIt()
    {
        var list = new UiDrawList(
            new DrawQuad[256],
            new DrawGlyphRun[64],
            new LaidOutGlyph[4096],
            new DrawPolyline[8],
            new System.Numerics.Vector2[1024]);
        list.StartFrame(new LaidOutRect(0, 0, Screen, Screen));
        _tree.WriteDrawList(list);
        _copy.Take(_tree, Frame);
    }

    // A kind that reports one field per row of something instead of per widget, which is what the boundary on
    // a widget's fields exists for.
    private sealed class ChattyType() : WidgetType(new Economicon.Core.NamespacedId("testing:chatty"))
    {
        protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip) => 0;

        protected internal override void WriteDrawList(
            WidgetTree tree, int widget, UiDrawList list)
        {
        }

        protected internal override bool TakesPointer(WidgetTree tree, int widget) => false;

        protected internal override void WriteState(WidgetTree tree, int widget, ReportedState state)
        {
            for (var field = 0; field <= ScreenCopy.MostFieldsAKindReports; field++)
            {
                state.Write("row", field);
            }
        }
    }
}
