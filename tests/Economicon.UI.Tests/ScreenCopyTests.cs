// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The copy an agent reads a screen from: every widget's ID, kind, text, where it sits and what state it is
/// in, taken at one point of the frame and answering from itself afterwards. A copy that read the live tree
/// instead would answer a half-rebuilt screen, and one that missed a widget's state would send an agent's
/// click at a button that cannot be pressed.
/// </summary>
[TestFixture]
internal sealed class ScreenCopyTests
{
    private const int PixelSize = 2;
    private const int Screen = 200;
    private const int RowHeight = 20;
    private const int HeaderHeight = 10;
    private const int HeaderPadding = 2;
    private const long Frame = 7;

    private static readonly string[] TabHeaders = ["goods", "other"];
    private static readonly object[] Rows = [new[] { "one", "two" }];

    private WidgetTree _tree = null!;
    private ScreenCopy _copy = null!;
    private int _top;
    private int _label;
    private int _button;
    private int _dead;
    private int _tabs;
    private int _inTheOtherTab;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        _top = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = RowHeight });
        _tabs = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Tabs),
            new WidgetLayout { Height = 2 * RowHeight },
            new TabsWidget(TabHeaders, HeaderHeight, HeaderPadding, Face, PixelSize));

        _label = _tree.Add(
            _top, _tree.KindFor(WidgetTree.Text), Filling, new TextWidget("goods", Face, PixelSize), id: "label");
        _button = _tree.Add(
            _top, _tree.KindFor(WidgetTree.Button), Filling, new ButtonWidget("buy", Face, PixelSize), id: "buy");
        _dead = _tree.Add(
            _top,
            _tree.KindFor(WidgetTree.Button),
            Filling,
            new ButtonWidget("sell", Face, PixelSize) { Enabled = false },
            id: "sell");

        var chosen = _tree.Add(_tabs, _tree.KindFor(WidgetTree.Row), Filling);
        var other = _tree.Add(_tabs, _tree.KindFor(WidgetTree.Row), Filling);
        _tree.Add(
            chosen,
            _tree.KindFor(WidgetTree.Table),
            Filling,
            new TableWidget(new WrittenRows(Rows), [RowHeight], RowHeight, Face, PixelSize));
        _inTheOtherTab = _tree.Add(
            other, _tree.KindFor(WidgetTree.Button), Filling, new ButtonWidget("hidden", Face, PixelSize));

        _tree.LayOut(Screen, Screen);
        _copy = new ScreenCopy();
    }

    private static IFontFace Face => new FixedAdvanceFontFace();

    private static WidgetLayout Filling => new() { Grow = 1 };

    [Test]
    public void Take_AScreen_HoldsEveryWidgetInTheTreesOwnOrder()
    {
        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.Count, Is.EqualTo(_tree.Count));
            Assert.That(_copy.Total, Is.EqualTo(_tree.Count));
            Assert.That(_copy.Frame, Is.EqualTo(Frame));
            Assert.That(_copy.IdOf(WidgetTree.Root).ToString(), Is.EqualTo("/"));
            Assert.That(_copy.IdOf(_label).ToString(), Is.EqualTo("label"));
            Assert.That(_copy.IdOf(_inTheOtherTab).ToString(), Is.EqualTo(_tree.IdOf(_inTheOtherTab)));
        });
    }

    [Test]
    public void Take_AWidgetAddedWithoutAnId_HoldsThePlaceTheTreeDerives()
    {
        _copy.Take(_tree, Frame);

        Assert.That(_copy.IdOf(_inTheOtherTab).ToString(), Is.EqualTo("/1/1/0"));
    }

    [Test]
    public void KindOf_EachWidget_IsTheKindsRegisteredId()
    {
        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.KindOf(WidgetTree.Root).ToString(), Is.EqualTo(WidgetTree.Column.ToString()));
            Assert.That(_copy.KindOf(_top).ToString(), Is.EqualTo(WidgetTree.Row.ToString()));
            Assert.That(_copy.KindOf(_button).ToString(), Is.EqualTo(WidgetTree.Button.ToString()));
            Assert.That(_copy.KindOf(_tabs).ToString(), Is.EqualTo(WidgetTree.Tabs.ToString()));
        });
    }

    [Test]
    public void TextOf_AWidgetThatSaysSomething_IsWhatItSays()
    {
        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.TextOf(_label).ToString(), Is.EqualTo("goods"));
            Assert.That(_copy.TextOf(_button).ToString(), Is.EqualTo("buy"));
            Assert.That(_copy.TextOf(_top).ToString(), Is.Empty);
        });
    }

    [Test]
    public void RectangleOf_EachWidget_IsWhereTheLastLayoutPutIt()
    {
        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.RectangleOf(_button), Is.EqualTo(_tree.RectangleOf(_button)));
            Assert.That(_copy.PixelRectangleOf(_button), Is.EqualTo(_tree.PixelRectangleOf(_button)));
        });
    }

    [Test]
    public void ParentOf_EachWidget_IsWhereItSitsInTheTree()
    {
        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.ParentOf(WidgetTree.Root), Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_copy.ParentOf(_label), Is.EqualTo(_top));
            Assert.That(_copy.FirstChildOf(_top), Is.EqualTo(_label));
            Assert.That(_copy.ChildCountOf(_top), Is.EqualTo(3));
            Assert.That(_copy.ChildCountOf(_label), Is.Zero);
        });
    }

    [Test]
    public void IsDisabled_AWidgetWhoseKindCanBeTurnedOff_SaysWhetherItIs()
    {
        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.IsDisabled(_dead), Is.True);
            Assert.That(_copy.IsDisabled(_button), Is.False);
            Assert.That(_copy.IsDisabled(_top), Is.False);
        });
    }

    [Test]
    public void IsShown_AWidgetInsideATabTheScreenDoesNotShow_IsFalse()
    {
        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.IsShown(_inTheOtherTab), Is.False);
            Assert.That(_copy.IsShown(_button), Is.True);
        });
    }

    [Test]
    public void Take_AScreenWithNoPixelsYet_IsRefusedAndHoldsNoHalfScreen()
    {
        _copy.Take(_tree, Frame);

        Assert.Throws<InvalidOperationException>(() => _copy.Take(new WidgetTree(), Frame + 1));

        Assert.Multiple(() =>
        {
            Assert.That(_copy.Count, Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => _copy.IdOf(WidgetTree.Root).ToString());
        });
    }

    [Test]
    public void IsFocused_TheWidgetTheKeyboardBelongsTo_IsTheOnlyOne()
    {
        _tree.Focus(_button);

        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.IsFocused(_button), Is.True);
            Assert.That(_copy.IsFocused(_dead), Is.False);
            Assert.That(_copy.IsFocused(_label), Is.False);
        });
    }
}
