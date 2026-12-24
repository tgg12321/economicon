// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What taking a copy of a screen costs on the frame path. A host may take one every frame, so a warmed copy
/// must touch the heap not at all: the widgets and the characters behind every ID, kind and run of text are
/// written over what the last copy held. A copy that allocated per widget would hitch the frame it is taken
/// on, and a screen that names none of its widgets - every ID derived from its place in the tree - must cost
/// no more than one that names them all. The state each kind reports costs nothing either: a kind writes
/// only runs of what it already holds, so a screen of every stateful kind copies as cheaply as a screen of
/// labels.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ScreenCopyAllocationTests
{
    private const int PixelSize = 2;
    private const int Screen = 400;
    private const int RowHeight = 4;
    private const int WarmUpCopies = 20;
    private const int MeasuredCopies = 200;
    private const int Widgets = ScreenCopy.DefaultLimit;
    private const int HeaderPadding = 2;

    private static readonly int[] ColumnWidths = [RowHeight, RowHeight];
    private static readonly string[] TabHeaders = ["goods", "other"];
    private static readonly object[] Rows = [new[] { "one", "three" }, new[] { "two", "four" }];
    private static readonly object[] OneColumn = [new[] { "one", "three" }];

    private readonly ScreenCopy _copy = new();

    private static Rgba White => new(255, 255, 255, 255);

    private static WidgetLayout Filling => new() { Grow = 1 };

    [Test]
    public void Take_TheSameScreenAgainAfterWarmUp_AllocatesNothing()
    {
        var tree = AScreen(named: true);

        var allocated = Allocation.Measure(WarmUpCopies, MeasuredCopies, _ => _copy.Take(tree, frame: 1));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_copy.Count, Is.EqualTo(Widgets));
        });
    }

    [Test]
    public void Take_AScreenWhoseWidgetsAreAllNamedByTheirPlaceInTheTree_AllocatesNothing()
    {
        var tree = AScreen(named: false);

        var allocated = Allocation.Measure(WarmUpCopies, MeasuredCopies, _ => _copy.Take(tree, frame: 1));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_copy.IdOf(Widgets - 1).ToString(), Does.StartWith("/"));
        });
    }

    [Test]
    public void Take_AScreenOfEveryKindThatReportsState_AllocatesNothing()
    {
        var tree = AScreenOfEveryStatefulKind();

        var allocated = Allocation.Measure(WarmUpCopies, MeasuredCopies, _ => _copy.Take(tree, frame: 1));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(TheFieldsOfEveryWidget(), Is.GreaterThan(0));
        });
    }

    private static WidgetTree AScreen(bool named)
    {
        var tree = new WidgetTree();
        var row = tree.KindFor(WidgetTree.Row);
        var button = tree.KindFor(WidgetTree.Button);
        var face = new FixedAdvanceFontFace();
        var holder = tree.Add(
            WidgetTree.Root, row, new WidgetLayout { Height = RowHeight }, id: named ? "holder" : null);
        for (var widget = 2; widget < Widgets; widget++)
        {
            tree.Add(
                holder,
                button,
                new WidgetLayout { Height = RowHeight },
                new ButtonWidget("buy", face, PixelSize),
                id: named ? $"buy-{widget}" : null);
        }

        tree.LayOut(Screen, Screen);
        return tree;
    }

    // One widget of every kind that reports state of its own, bound where a binding is what is reported, so
    // the measured copy walks each kind's WriteState once a copy.
    private static WidgetTree AScreenOfEveryStatefulKind()
    {
        var tree = new WidgetTree();
        var face = new FixedAdvanceFontFace();
        var view = new WarmthView { Place = "Rimehold" };
        var bound = new BoundValues<WarmthView>(view);

        var label = new TextWidget(string.Empty, face, PixelSize);
        bound.Shows(label, "Place", view.Text);
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Text), Filling, label);

        var checkbox = new CheckboxWidget("freezing", face, PixelSize);
        bound.Shows(checkbox, "Freezing", view.Truth);
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Checkbox), Filling, checkbox);

        var button = tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Button),
            Filling,
            new ButtonWidget("warm", face, PixelSize));
        bound.Gives(tree, button, "warm", view.Give);

        var field = new TextFieldWidget(face, PixelSize);
        field.Editable.Show("goods");
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.TextField), Filling, field);

        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Table),
            Filling,
            new TableWidget(new WrittenRows(Rows), ColumnWidths, RowHeight, face, PixelSize));
        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.List),
            Filling,
            new ListWidget(new WrittenRows(OneColumn), RowHeight, face, PixelSize));

        var chart = new LineChartWidget(face, PixelSize);
        var series = new ChartSeries(capacity: 4, plotColumns: 4);
        series.Append(tick: 1, value: 2);
        chart.Add(series, White);
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.LineChart), Filling, chart);

        var bars = new BarChartWidget(face, PixelSize);
        bars.Show([1, 2], White);
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.BarChart), Filling, bars);

        // Last of the root's children, because a widget's children must be added together and the tabs hold
        // the content of each tab as one of their own.
        var tabs = tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Tabs),
            Filling,
            new TabsWidget(TabHeaders, RowHeight, HeaderPadding, face, PixelSize));
        tree.Add(tabs, tree.KindFor(WidgetTree.Row), Filling);
        tree.Add(tabs, tree.KindFor(WidgetTree.Row), Filling);

        tree.LayOut(Screen, Screen);
        return tree;
    }

    // Reads every field of every widget of the copy, so a copy that reported none would not pass for one
    // that allocated nothing.
    private int TheFieldsOfEveryWidget()
    {
        var fields = 0;
        for (var at = 0; at < _copy.Count; at++)
        {
            fields += _copy.FieldCountOf(at);
        }

        return fields;
    }
}
