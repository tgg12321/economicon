// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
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
    private static readonly object[] TwoRowsOfTwo = [new[] { "one", "two" }, new[] { "three", "four" }];
    private static readonly object[] TwoRowsOfOne = [new[] { "one", "three" }];

    private readonly ScreenCopy _copy = new();

    private WidgetTree _tree = null!;

    [SetUp]
    public void BuildTheScreen() => _tree = new WidgetTree();

    private static IFontFace Face => new FixedAdvanceFontFace();

    private static WidgetLayout Filling => new() { Grow = 1 };

    [Test]
    public void Take_AButton_ReportsWhetherItIsBeingPressed()
    {
        var button = Added(WidgetTree.Button, new ButtonWidget("buy", Face, PixelSize));

        Assert.That(TheStateOf(button), Is.EqualTo("pressed=false"));
    }

    [Test]
    public void Take_AButtonThePointerIsHoldingDown_ReportsItAsPressed()
    {
        var button = Added(WidgetTree.Button, new ButtonWidget("buy", Face, PixelSize));
        _tree.LayOut(Screen, Screen);
        _tree.ReportPointer(new PointerFrame(1, 1) { WentDown = true }, WidgetLooks.Neutral);
        _copy.Take(_tree, Frame);

        Assert.That(TheStateOf(button), Is.EqualTo("pressed=true"));
    }

    [Test]
    public void Take_ACheckboxThatIsOn_ReportsThatItIsChecked()
    {
        var checkbox = Added(
            WidgetTree.Checkbox, new CheckboxWidget("freezing", Face, PixelSize) { Checked = true });

        Assert.That(TheStateOf(checkbox), Is.EqualTo("checked=true"));
    }

    [Test]
    public void Take_ATextFieldWithASelection_ReportsItsCaretAndBothEndsOfTheSelection()
    {
        var field = new TextFieldWidget(Face, PixelSize);
        field.Editable.Show("goods");
        field.Editable.Move(CaretStep.ToTheEnd, extendingTheSelection: false);
        field.Editable.Move(CaretStep.Left, extendingTheSelection: true);
        var widget = Added(WidgetTree.TextField, field);

        Assert.That(TheStateOf(widget), Is.EqualTo("caret=4 selectionFrom=4 selectionTo=5"));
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
            Is.EqualTo("selectedRow=1 rowCount=2 scrollOffset=0 sortedColumn=-1 sortedDirection=ascending"));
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
            Is.EqualTo("selectedRow=-1 rowCount=2 scrollOffset=0 sortedColumn=1 sortedDirection=descending"));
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
    public void Take_ALineChartHoldingPoints_ReportsItsSeriesAndThePointsTheyHoldBetweenThem()
    {
        var chart = new LineChartWidget(Face, PixelSize);
        var series = new ChartSeries(capacity: 8, plotColumns: 8);
        series.Append(tick: 1, value: 2);
        series.Append(tick: 2, value: 4);
        chart.Add(series, new Economicon.Render.Rgba(255, 255, 255, 255));
        var widget = Added(WidgetTree.LineChart, chart);

        Assert.That(TheStateOf(widget), Is.EqualTo("series=1 points=2"));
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

        Assert.That(TheStateOf(widget), Is.EqualTo("pressed=false command=warm"));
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
        var fields = new StringBuilder();
        for (var field = 0; field < _copy.FieldCountOf(widget); field++)
        {
            var reported = _copy.FieldOf(widget, field);
            fields.Append(field == 0 ? string.Empty : " ").Append(reported.Name).Append('=');
            switch (reported.Kind)
            {
                case ReportedFieldKind.Text:
                    fields.Append(reported.Text);
                    break;
                case ReportedFieldKind.Truth:
                    fields.Append(reported.Truth ? "true" : "false");
                    break;
                default:
                    fields.Append(reported.Whole.ToString(CultureInfo.InvariantCulture));
                    break;
            }
        }

        return fields.ToString();
    }

    // A kind that reports one field per row of something instead of per widget, which is what the boundary on
    // a widget's fields exists for.
    private sealed class ChattyType() : WidgetType(new Economicon.Core.NamespacedId("testing:chatty"))
    {
        protected internal override int LayOut(WidgetTree tree, int widget, LaidOutRect clip) => 0;

        protected internal override void WriteDrawList(
            WidgetTree tree, int widget, UiDrawList list, WidgetLooks looks)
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
