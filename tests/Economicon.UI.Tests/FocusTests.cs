// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Which widget the keyboard belongs to, and the order Tab walks a screen in: one screen holding a label, a
/// button, a disabled button, a checkbox, tabs with a table in the chosen tab and a button in the other, and
/// a list, so one fixture holds every case the order has to answer - a kind that takes no focus, a widget
/// that is disabled, and a widget the screen is not showing.
/// </summary>
[TestFixture]
internal sealed class FocusTests
{
    private const int PixelSize = 2;
    private const int Screen = 200;
    private const int RowHeight = 20;
    private const int HeaderHeight = 10;
    private const int HeaderPadding = 2;

    private static readonly string[] TabHeaders = ["goods", "other"];
    private static readonly object[] Rows = [new[] { "one", "two" }];

    private WidgetTree _tree = null!;
    private int _label;
    private int _button;
    private int _dead;
    private int _checkbox;
    private int _tabs;
    private int _table;
    private int _list;
    private int _inTheOtherTab;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        var top = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = RowHeight });
        _tabs = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Tabs),
            new WidgetLayout { Height = 2 * RowHeight },
            new TabsWidget(TabHeaders, HeaderHeight, HeaderPadding, Face, PixelSize));
        _list = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.List),
            new WidgetLayout { Height = RowHeight },
            new ListWidget(new WrittenRows(Rows), RowHeight, Face, PixelSize));

        _label = _tree.Add(
            top, _tree.KindFor(WidgetTree.Text), Filling, new TextWidget("label", Face, PixelSize));
        _button = _tree.Add(
            top, _tree.KindFor(WidgetTree.Button), Filling, new ButtonWidget("buy", Face, PixelSize));
        _dead = _tree.Add(
            top,
            _tree.KindFor(WidgetTree.Button),
            Filling,
            new ButtonWidget("sell", Face, PixelSize) { Enabled = false });
        _checkbox = _tree.Add(
            top, _tree.KindFor(WidgetTree.Checkbox), Filling, new CheckboxWidget("wanted", Face, PixelSize));

        var chosen = _tree.Add(_tabs, _tree.KindFor(WidgetTree.Row), Filling);
        var other = _tree.Add(_tabs, _tree.KindFor(WidgetTree.Row), Filling);
        _table = _tree.Add(
            chosen,
            _tree.KindFor(WidgetTree.Table),
            Filling,
            new TableWidget(new WrittenRows(Rows), [RowHeight], RowHeight, Face, PixelSize));
        _inTheOtherTab = _tree.Add(
            other, _tree.KindFor(WidgetTree.Button), Filling, new ButtonWidget("hidden", Face, PixelSize));

        _tree.LayOut(Screen, Screen);
    }

    private static IFontFace Face => new FixedAdvanceFontFace();

    private static WidgetLayout Filling => new() { Grow = 1 };

    [Test]
    public void Focused_AScreenNothingHasFocused_IsNoWidget()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_tree.Focused, Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_tree.IsFocused(_button), Is.False);
        });
    }

    /// <summary>
    /// Tree order is the order the screen reads in - a parent, then what it holds - and not the order the
    /// widgets were added in: the table inside the chosen tab comes before the list that follows the tabs,
    /// though it was added after it. The label takes no focus, the disabled button takes none, and the button
    /// in the tab nobody chose is not on the screen at all.
    /// </summary>
    [Test]
    public void FocusTheNext_OverAScreenOfEveryKind_VisitsWhatTakesFocusInTreeOrderAndWrapsAtTheEnd()
    {
        var visited = TheOrderTabVisits(stops: 6);

        Assert.That(visited, Is.EqualTo(new[] { _button, _checkbox, _tabs, _table, _list, _button }));
    }

    [Test]
    public void FocusThePrevious_FromNothingFocused_VisitsTheSameWidgetsBackwardsAndWrapsAtTheStart()
    {
        var visited = TheOrderShiftTabVisits(stops: 6);

        Assert.That(visited, Is.EqualTo(new[] { _list, _table, _tabs, _checkbox, _button, _list }));
    }

    [Test]
    public void FocusTheNext_WithTheLabelTheDeadButtonAndTheHiddenButtonOnTheScreen_VisitsNoneOfThem()
    {
        var visited = TheOrderTabVisits(stops: 5);

        Assert.Multiple(() =>
        {
            Assert.That(visited, Has.None.EqualTo(_label), "a kind that takes no focus");
            Assert.That(visited, Has.None.EqualTo(_dead), "a disabled button");
            Assert.That(visited, Has.None.EqualTo(_inTheOtherTab), "a widget in the tab nobody chose");
        });
    }

    [Test]
    public void FocusTheNext_AfterTheChosenTabChanged_VisitsTheWidgetOfTheTabNowShown()
    {
        _tree.StateOf<TabsWidget>(_tabs).Chosen = 1;
        _tree.LayOut(Screen, Screen);

        var visited = TheOrderTabVisits(stops: 4);

        Assert.That(visited, Is.EqualTo(new[] { _button, _checkbox, _tabs, _inTheOtherTab }));
    }

    [Test]
    public void FocusTheNext_OnAScreenWithOneWidgetThatTakesFocus_LeavesItFocusedAndSaysTheScreenHasIt()
    {
        var one = new WidgetTree();
        var only = one.Add(
            WidgetTree.Root, one.KindFor(WidgetTree.Button), Filling, new ButtonWidget("buy", Face, PixelSize));
        one.LayOut(Screen, Screen);
        one.Focus(only);

        Assert.Multiple(() =>
        {
            Assert.That(one.FocusTheNext(), Is.True, "the one stop keeps the focus rather than losing it");
            Assert.That(one.Focused, Is.EqualTo(only));
            Assert.That(one.FocusThePrevious(), Is.True);
            Assert.That(one.Focused, Is.EqualTo(only));
        });
    }

    [Test]
    public void Focus_AWidgetWhoseKindTakesNoFocus_IsRefusedByName()
    {
        var refused = Assert.Throws<ArgumentException>(() => _tree.Focus(_label));

        Assert.That(refused!.Message, Does.Contain(WidgetTree.Text.ToString()));
    }

    [Test]
    public void Focus_ADisabledButton_IsRefusedRatherThanLeavingTheKeyboardOnADeadWidget()
    {
        Assert.Throws<ArgumentException>(() => _tree.Focus(_dead));
    }

    [Test]
    public void Focused_AfterTheFocusedWidgetWasRemovedByARebuild_IsNoWidgetRatherThanWhatTookItsIndex()
    {
        _tree.Focus(_button);

        _tree.Clear();
        var rebuilt = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Button), Filling, new ButtonWidget("new", Face, PixelSize));

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Focused, Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_tree.IsFocused(rebuilt), Is.False);
        });
    }

    [Test]
    public void FocusTheNext_OnAnEmptyScreen_FocusesNothingWithoutError()
    {
        var empty = new WidgetTree();
        empty.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(empty.FocusTheNext(), Is.False);
            Assert.That(empty.FocusThePrevious(), Is.False);
            Assert.That(empty.Focused, Is.EqualTo(WidgetTree.NoWidget));
        });
    }

    [Test]
    public void FocusTheNext_OnAScreenWhereNoKindTakesFocus_FocusesNothingWithoutError()
    {
        var labels = new WidgetTree();
        labels.Add(WidgetTree.Root, labels.KindFor(WidgetTree.Text), Filling, new TextWidget("one", Face, PixelSize));
        labels.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(labels.FocusTheNext(), Is.False);
            Assert.That(labels.FocusThePrevious(), Is.False);
        });
    }

    [Test]
    public void TakesFocus_EachKindOnTheScreen_SaysWhetherTheKeyboardCanReachIt()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_tree.TakesFocus(_button), Is.True);
            Assert.That(_tree.TakesFocus(_dead), Is.False, "a disabled button");
            Assert.That(_tree.TakesFocus(_checkbox), Is.True);
            Assert.That(_tree.TakesFocus(_tabs), Is.True);
            Assert.That(_tree.TakesFocus(_table), Is.True);
            Assert.That(_tree.TakesFocus(_list), Is.True);
            Assert.That(_tree.TakesFocus(_label), Is.False, "a text label");
            Assert.That(_tree.TakesFocus(WidgetTree.Root), Is.False, "a container");
        });
    }

    /// <summary>
    /// A list and a table are one stop each: their rows are theirs to move through by the arrow keys, not
    /// Tab's, so Tab leaves a list of ten thousand rows in one press rather than ten thousand.
    /// </summary>
    [Test]
    public void FocusTheNext_FromAListOfManyRows_GoesStraightOnToTheWidgetAfterIt()
    {
        _tree.StateOf<ListWidget>(_list).Select(1);
        _tree.Focus(_list);

        _tree.FocusTheNext();

        Assert.That(_tree.Focused, Is.EqualTo(_button), "the list wrapped round to the first stop");
    }

    [Test]
    public void Focused_AWidgetDisabledWhileItHeldTheFocus_IsNoWidget()
    {
        _tree.Focus(_button);

        _tree.StateOf<ButtonWidget>(_button).Enabled = false;

        Assert.That(
            _tree.Focused,
            Is.EqualTo(WidgetTree.NoWidget),
            "a widget the player cannot work any more does not keep the keyboard");
    }

    [Test]
    public void Focused_AWidgetInATabChosenAwayWhileItHeldTheFocus_IsNoWidget()
    {
        _tree.Focus(_table);

        _tree.StateOf<TabsWidget>(_tabs).Chosen = 1;
        _tree.LayOut(Screen, Screen);

        Assert.That(
            _tree.Focused,
            Is.EqualTo(WidgetTree.NoWidget),
            "a widget the screen no longer shows does not keep the keyboard");
    }

    [Test]
    public void ReportPointer_APressOnAWidgetThatTakesFocus_MovesTheFocusToIt()
    {
        _tree.ReportPointer(APressOn(_checkbox), WidgetLooks.Neutral);

        Assert.That(_tree.Focused, Is.EqualTo(_checkbox));
    }

    [Test]
    public void ReportPointer_APressWhereNothingTakesTheFocus_LeavesTheFocusWhereItWas()
    {
        _tree.Focus(_button);

        _tree.ReportPointer(APressOn(_label), WidgetLooks.Neutral);

        Assert.That(
            _tree.Focused,
            Is.EqualTo(_button),
            "a press on a label is nothing the keyboard can be given to, so it keeps what it had");
    }

    [Test]
    public void ReportPointer_APressOnADisabledButton_LeavesTheFocusWhereItWas()
    {
        _tree.Focus(_button);

        _tree.ReportPointer(APressOn(_dead), WidgetLooks.Neutral);

        Assert.That(_tree.Focused, Is.EqualTo(_button));
    }

    private PointerFrame APressOn(int widget)
    {
        var box = _tree.PixelRectangleOf(widget);
        return new PointerFrame(box.X + (box.Width / 2), box.Y + (box.Height / 2))
        {
            WentDown = true,
            IsDown = true,
        };
    }

    private int[] TheOrderTabVisits(int stops)
    {
        var visited = new int[stops];
        for (var stop = 0; stop < stops; stop++)
        {
            _tree.FocusTheNext();
            visited[stop] = _tree.Focused;
        }

        return visited;
    }

    private int[] TheOrderShiftTabVisits(int stops)
    {
        var visited = new int[stops];
        for (var stop = 0; stop < stops; stop++)
        {
            _tree.FocusThePrevious();
            visited[stop] = _tree.Focused;
        }

        return visited;
    }
}
