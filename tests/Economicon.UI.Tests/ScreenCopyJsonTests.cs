// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The JSON an agent reads a screen from. The shape is held to a golden file because it is an interface
/// outside this process: a field renamed or dropped breaks every script written against it. The writing
/// reads the copy alone, so a screen rebuilt between the copy and the writing cannot change a single byte.
/// </summary>
[TestFixture]
internal sealed class ScreenCopyJsonTests
{
    private const int PixelSize = 2;
    private const int Screen = 96;
    private const int RowHeight = 20;
    private const int HeaderHeight = 10;
    private const int HeaderPadding = 2;

    // Three pixels to two logical units, so that the golden file shows a widget's pixel box is not its
    // logical box: a reader taking one for the other would click in the wrong place at any other scale.
    private static readonly UiScale ThreeToTwo = UiScale.OfRatio(3, 2);
    private static readonly string[] TabHeaders = ["goods", "other"];
    private static readonly string[] ColumnHeaders = ["name", "price"];
    private static readonly string[] Goods = ["cloth", "ale", "iron"];
    private static readonly long[] Prices = [30, 50, 10];
    private static readonly int[] ColumnWidths = [40, 40];

    private WidgetTree _tree = null!;
    private ScreenCopy _copy = null!;
    private int _button;
    private int _field;
    private int _tabs;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        var top = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = RowHeight }, id: "top");
        _field = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.TextField),
            new WidgetLayout { Height = RowHeight },
            new TextFieldWidget(Face, PixelSize, mostCharacters: 8));
        _tabs = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Tabs),
            new WidgetLayout { Height = 2 * RowHeight },
            new TabsWidget(TabHeaders, HeaderHeight, HeaderPadding, Face, PixelSize));

        var label = _tree.Add(
            top, _tree.KindFor(WidgetTree.Text), Filling, new TextWidget("goods", Face, PixelSize), id: "label");
        _button = _tree.Add(
            top, _tree.KindFor(WidgetTree.Button), Filling, new ButtonWidget("buy", Face, PixelSize), id: "buy");
        _tree.Add(
            top,
            _tree.KindFor(WidgetTree.Button),
            Filling,
            new ButtonWidget("sell", Face, PixelSize) { Enabled = false },
            id: "sell");

        var chosen = _tree.Add(_tabs, _tree.KindFor(WidgetTree.Row), Filling, id: "goods-tab");
        var other = _tree.Add(_tabs, _tree.KindFor(WidgetTree.Row), Filling, id: "other-tab");
        _tree.Add(
            chosen, _tree.KindFor(WidgetTree.Text), Filling, new TextWidget("shown", Face, PixelSize), id: "shown");
        _tree.Add(
            other, _tree.KindFor(WidgetTree.Text), Filling, new TextWidget("hidden", Face, PixelSize), id: "hidden");

        _tree.StateOf<TextFieldWidget>(_field).Editable.Show("before");

        // One widget showing a view model property and one button giving a command, so the golden records
        // what a bound widget reports as well as what an unbound one does.
        var view = new WarmthView { Place = "goods" };
        var bound = new BoundValues<WarmthView>(view);
        bound.Shows(_tree.StateOf<TextWidget>(label), "Place", view.Text);
        bound.Gives(_tree, _button, "warm", view.Give);
        _tree.Focus(_button);
        _tree.LayOut(Screen, Screen, ThreeToTwo);
        _copy = new ScreenCopy();
    }

    private static IFontFace Face => new FixedAdvanceFontFace();

    private static WidgetLayout Filling => new() { Grow = 1 };

    [Test]
    public void Write_ACopyOfAScreen_IsTheShapeAnAgentReads()
    {
        _copy.Take(_tree, frame: 7);

        Golden.Verify(Written(_copy), "ScreenCopyJson");
    }

    [Test]
    public void Write_APageOfAScreen_CarriesTheWidgetItStartsAtAndTheNextOne()
    {
        _copy.Take(_tree, frame: 7, from: 3, limit: 2);

        Golden.Verify(Written(_copy), "ScreenCopyPageJson");
    }

    [Test]
    public void Write_AWidgetWhoseKindReportsNothing_CarriesAnEmptyStateObjectAndNoFields()
    {
        _copy.Take(_tree, frame: 7);

        Assert.That(
            Written(_copy),
            Does.Contain(@"""id"":""other-tab"",""kind"":""engine:row"",")
                .And.Contain(@"""focused"":false,""rows"":null,""state"":{}},{""widget"":9"));
    }

    [Test]
    public void Write_AScreenHoldingATable_CarriesItsRowsAndTheWayToPageTheRest()
    {
        var tree = new WidgetTree();
        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Height = 3 * RowHeight },
            new TableWidget(
                new WrittenRows([Goods, Prices]), ColumnWidths, RowHeight, Face, PixelSize, ColumnHeaders),
            id: "goods");
        tree.LayOut(Screen, Screen, ThreeToTwo);
        _copy.Take(tree, frame: 7, rowLimit: 2);

        Golden.Verify(Written(_copy), "ScreenCopyRowsJson");
    }

    [Test]
    public void Write_AfterTheScreenChanged_IsTheSameBytesAsBeforeItChanged()
    {
        _copy.Take(_tree, frame: 7);
        var before = Written(_copy);

        _tree.StateOf<ButtonWidget>(_button).Label.Text = "something else";
        _tree.StateOf<ButtonWidget>(_button).Enabled = false;
        _tree.StateOf<TextFieldWidget>(_field).Editable.Show("after");
        _tree.Clear();
        _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Row), default, id: "rebuilt");
        _tree.LayOut(Screen, Screen, ThreeToTwo);

        Assert.That(Written(_copy), Is.EqualTo(before));
    }

    private static string Written(ScreenCopy copy)
    {
        using var output = new MemoryStream();
        ScreenCopyJson.Write(copy, output);
        return Encoding.UTF8.GetString(output.ToArray());
    }
}
