// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What the navigation actions do to the widget that holds the keyboard: one screen with a list, a strip of
/// tabs, a button and a checkbox on it, driven only through <see cref="WidgetTree.Navigate"/>, which is the
/// whole of what a host tells a screen about the keyboard.
/// </summary>
[TestFixture]
internal sealed class NavigationTests
{
    private const int PixelSize = 2;
    private const int Screen = 200;
    private const int RowHeight = 20;
    private const int HeaderHeight = 10;
    private const int HeaderPadding = 2;

    /// <summary>The rows the list's box shows whole, which is what a page key moves it by.</summary>
    private const int RowsTheListShows = 3;

    private static readonly string[] TabHeaders = ["goods", "trade", "other"];
    private static readonly object[] Rows = [new[] { "one", "two", "three", "four", "five", "six", "seven" }];

    private WidgetTree _tree = null!;
    private ListWidget _list = null!;
    private TabsWidget _tabs = null!;
    private CheckboxWidget _checkbox = null!;
    private int _listWidget;
    private int _tabsWidget;
    private int _button;
    private int _checkboxWidget;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        _list = new ListWidget(new WrittenRows(Rows), RowHeight, Face, PixelSize);
        _tabs = new TabsWidget(TabHeaders, HeaderHeight, HeaderPadding, Face, PixelSize);
        _checkbox = new CheckboxWidget("wanted", Face, PixelSize);

        _listWidget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.List),
            new WidgetLayout { Height = RowsTheListShows * RowHeight },
            _list);
        _tabsWidget = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Tabs), new WidgetLayout { Height = RowHeight }, _tabs);
        _button = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Height = RowHeight },
            new ButtonWidget("buy", Face, PixelSize));
        _checkboxWidget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Checkbox),
            new WidgetLayout { Height = RowHeight },
            _checkbox);

        // All of the root's children first: a widget's children are one span of the tree, so the content of
        // each tab is added only once nothing more is going under the root.
        for (var tab = 0; tab < TabHeaders.Length; tab++)
        {
            _tree.Add(_tabsWidget, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });
        }

        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void Navigate_FocusTheNextWithNothingFocused_TakesTheFirstStopOfTheOrder()
    {
        var answered = _tree.Navigate(NavigationAction.FocusTheNext);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(_listWidget));
            Assert.That(_tree.Focused, Is.EqualTo(_listWidget));
        });
    }

    [Test]
    public void Navigate_FocusThePreviousWithNothingFocused_TakesTheLastStopOfTheOrder()
    {
        var answered = _tree.Navigate(NavigationAction.FocusThePrevious);

        Assert.That(answered, Is.EqualTo(_checkboxWidget));
    }

    [Test]
    public void Navigate_AMoveWithNothingFocused_IsAnsweredByNoWidget()
    {
        var answered = _tree.Navigate(NavigationAction.MoveDown);

        Assert.That(answered, Is.EqualTo(WidgetTree.NoWidget));
    }

    [Test]
    public void Navigate_MoveDownOnAFocusedList_PicksTheFirstRow()
    {
        _tree.Focus(_listWidget);

        var answered = _tree.Navigate(NavigationAction.MoveDown);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(_listWidget));
            Assert.That(_list.SelectedRow, Is.Zero);
        });
    }

    [Test]
    public void Navigate_MoveDownTwiceOnAFocusedList_PicksTheSecondRow()
    {
        _tree.Focus(_listWidget);

        _tree.Navigate(NavigationAction.MoveDown);
        _tree.Navigate(NavigationAction.MoveDown);

        Assert.That(_list.SelectedRow, Is.EqualTo(1));
    }

    /// <summary>
    /// The repeat a held key arrives as is one more call and nothing else, so the move a key makes is the
    /// same whether the system sent it as a press or as its own repeat of that press.
    /// </summary>
    [Test]
    public void Navigate_MoveDownOnceAndThenFourMoreTimes_PicksTheFifthRow()
    {
        _tree.Focus(_listWidget);
        _tree.Navigate(NavigationAction.MoveDown);

        for (var repeat = 0; repeat < 4; repeat++)
        {
            _tree.Navigate(NavigationAction.MoveDown);
        }

        Assert.That(_list.SelectedRow, Is.EqualTo(4));
    }

    [Test]
    public void Navigate_MoveUpFromTheFirstRowOfAList_StaysOnItRatherThanWrapping()
    {
        _tree.Focus(_listWidget);
        _tree.Navigate(NavigationAction.MoveDown);

        var answered = _tree.Navigate(NavigationAction.MoveUp);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(_listWidget), "the list kept the key rather than letting it out");
            Assert.That(_list.SelectedRow, Is.Zero);
        });
    }

    [Test]
    public void Navigate_MoveDownFromTheLastRowOfAList_StaysOnItRatherThanWrapping()
    {
        _tree.Focus(_listWidget);
        _tree.Navigate(NavigationAction.MoveToTheLast);

        _tree.Navigate(NavigationAction.MoveDown);

        Assert.That(_list.SelectedRow, Is.EqualTo(6));
    }

    [Test]
    public void Navigate_MoveToTheLastOnAFocusedList_PicksTheLastRowAndScrollsItIntoView()
    {
        _tree.Focus(_listWidget);

        _tree.Navigate(NavigationAction.MoveToTheLast);
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_list.SelectedRow, Is.EqualTo(6));
            Assert.That(TheListsBoxHolds(TheRectangleOfTheListsPickedRow()), Is.True);
        });
    }

    [Test]
    public void Navigate_MoveToTheFirstAfterReachingTheLast_PicksTheFirstRowAndScrollsBackToIt()
    {
        _tree.Focus(_listWidget);
        _tree.Navigate(NavigationAction.MoveToTheLast);
        _tree.LayOut(Screen, Screen);

        _tree.Navigate(NavigationAction.MoveToTheFirst);
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_list.SelectedRow, Is.Zero);
            Assert.That(_list.ScrollOffset, Is.Zero);
            Assert.That(TheListsBoxHolds(TheRectangleOfTheListsPickedRow()), Is.True);
        });
    }

    [Test]
    public void Navigate_MoveDownAPageOnAFocusedList_MovesByTheRowsItsBoxShows()
    {
        _tree.Focus(_listWidget);
        _tree.Navigate(NavigationAction.MoveToTheFirst);

        _tree.Navigate(NavigationAction.MoveDownAPage);
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_list.SelectedRow, Is.EqualTo(RowsTheListShows));
            Assert.That(TheListsBoxHolds(TheRectangleOfTheListsPickedRow()), Is.True);
        });
    }

    [Test]
    public void Navigate_MoveUpAPageAfterTwoPagesDown_ComesBackOneScreenful()
    {
        _tree.Focus(_listWidget);
        _tree.Navigate(NavigationAction.MoveToTheFirst);
        _tree.Navigate(NavigationAction.MoveDownAPage);
        _tree.Navigate(NavigationAction.MoveDownAPage);

        _tree.Navigate(NavigationAction.MoveUpAPage);

        Assert.That(_list.SelectedRow, Is.EqualTo(RowsTheListShows));
    }

    [Test]
    public void Navigate_ASidewaysArrowOnAFocusedList_IsLeftToTheHostBecauseAListHasOneColumn()
    {
        _tree.Focus(_listWidget);

        var answered = _tree.Navigate(NavigationAction.MoveRight);

        Assert.That(answered, Is.EqualTo(WidgetTree.NoWidget));
    }

    [Test]
    public void Navigate_MoveRightOnAFocusedStripOfTabs_ChoosesTheTabBesideTheChosenOne()
    {
        _tree.Focus(_tabsWidget);

        var answered = _tree.Navigate(NavigationAction.MoveRight);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(_tabsWidget));
            Assert.That(_tabs.Chosen, Is.EqualTo(1));
        });
    }

    [Test]
    public void Navigate_MoveRightFromTheLastTab_WrapsRoundToTheFirst()
    {
        _tree.Focus(_tabsWidget);
        _tree.Navigate(NavigationAction.MoveToTheLast);

        _tree.Navigate(NavigationAction.MoveRight);

        Assert.That(_tabs.Chosen, Is.Zero);
    }

    [Test]
    public void Navigate_MoveLeftFromTheFirstTab_WrapsRoundToTheLast()
    {
        _tree.Focus(_tabsWidget);

        _tree.Navigate(NavigationAction.MoveLeft);

        Assert.That(_tabs.Chosen, Is.EqualTo(TabHeaders.Length - 1));
    }

    [Test]
    public void Navigate_MoveToTheFirstAndTheLastOnAFocusedStripOfTabs_ChoosesTheEndTabs()
    {
        _tree.Focus(_tabsWidget);

        _tree.Navigate(NavigationAction.MoveToTheLast);
        var last = _tabs.Chosen;
        _tree.Navigate(NavigationAction.MoveToTheFirst);

        Assert.Multiple(() =>
        {
            Assert.That(last, Is.EqualTo(TabHeaders.Length - 1));
            Assert.That(_tabs.Chosen, Is.Zero);
        });
    }

    /// <summary>
    /// A strip has no screenful to page through, and every browser's own tabs answer the page keys with the
    /// tab beside the chosen one, so these keys do here too rather than doing nothing.
    /// </summary>
    [Test]
    public void Navigate_MoveDownAPageOnAFocusedStripOfTabs_ChoosesTheTabBesideTheChosenOne()
    {
        _tree.Focus(_tabsWidget);

        var answered = _tree.Navigate(NavigationAction.MoveDownAPage);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(_tabsWidget));
            Assert.That(_tabs.Chosen, Is.EqualTo(1));
        });
    }

    [Test]
    public void Navigate_MoveUpAPageFromTheFirstTab_WrapsRoundToTheLastAsTheSidewaysArrowDoes()
    {
        _tree.Focus(_tabsWidget);

        _tree.Navigate(NavigationAction.MoveUpAPage);

        Assert.That(_tabs.Chosen, Is.EqualTo(TabHeaders.Length - 1));
    }

    [Test]
    public void Navigate_MoveDownOnAFocusedStripOfTabs_IsLeftToTheHost()
    {
        _tree.Focus(_tabsWidget);

        var answered = _tree.Navigate(NavigationAction.MoveDown);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(_tabs.Chosen, Is.Zero);
        });
    }

    [Test]
    public void Navigate_ActivateOnAFocusedButton_PressesThatButton()
    {
        _tree.Focus(_button);

        var answered = _tree.Navigate(NavigationAction.Activate);

        Assert.That(answered, Is.EqualTo(_button));
    }

    [Test]
    public void Navigate_AMoveOnAFocusedButton_IsLeftToTheHost()
    {
        _tree.Focus(_button);

        var answered = _tree.Navigate(NavigationAction.MoveDown);

        Assert.That(answered, Is.EqualTo(WidgetTree.NoWidget));
    }

    [Test]
    public void Navigate_ActivateOnAFocusedCheckbox_TurnsItOn()
    {
        _tree.Focus(_checkboxWidget);

        var answered = _tree.Navigate(NavigationAction.Activate);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(_checkboxWidget));
            Assert.That(_checkbox.Checked, Is.True);
        });
    }

    [Test]
    public void Navigate_ActivateTwiceOnAFocusedCheckbox_TurnsItOnAndOffAgain()
    {
        _tree.Focus(_checkboxWidget);

        _tree.Navigate(NavigationAction.Activate);
        _tree.Navigate(NavigationAction.Activate);

        Assert.That(_checkbox.Checked, Is.False);
    }

    [Test]
    public void Navigate_ActivateOnAFocusedList_IsLeftToTheHostBecauseTheArrowsAlreadyPickTheRow()
    {
        _tree.Focus(_listWidget);

        var answered = _tree.Navigate(NavigationAction.Activate);

        Assert.That(answered, Is.EqualTo(WidgetTree.NoWidget));
    }

    [Test]
    public void Navigate_CancelOnEveryFocusedWidgetOfThisScreen_IsLeftToTheHost()
    {
        _tree.Focus(_listWidget);
        var onTheList = _tree.Navigate(NavigationAction.Cancel);
        _tree.Focus(_tabsWidget);
        var onTheTabs = _tree.Navigate(NavigationAction.Cancel);
        _tree.Focus(_checkboxWidget);
        var onTheCheckbox = _tree.Navigate(NavigationAction.Cancel);

        Assert.Multiple(() =>
        {
            Assert.That(onTheList, Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(onTheTabs, Is.EqualTo(WidgetTree.NoWidget));
            Assert.That(onTheCheckbox, Is.EqualTo(WidgetTree.NoWidget));
        });
    }

    [Test]
    public void Navigate_AMoveOnAFocusedListOfNoRows_LeavesNoRowPicked()
    {
        var tree = new WidgetTree();
        var empty = new ListWidget(new WrittenRows([Array.Empty<string>()]), RowHeight, Face, PixelSize);
        var widget = tree.Add(
            WidgetTree.Root, tree.KindFor(WidgetTree.List), new WidgetLayout { Grow = 1 }, empty);
        tree.LayOut(Screen, Screen);
        tree.Focus(widget);

        var answered = tree.Navigate(NavigationAction.MoveDown);

        Assert.Multiple(() =>
        {
            Assert.That(answered, Is.EqualTo(widget), "the list kept the key rather than letting it out");
            Assert.That(empty.SelectedRow, Is.EqualTo(ListWidget.NoRow));
        });
    }

    private static IFontFace Face => new FixedAdvanceFontFace();

    /// <summary>Whether a row's rectangle is wholly inside the box the list's rows are laid out in.</summary>
    private bool TheListsBoxHolds(LaidOutRect row)
    {
        var box = _tree.ContentBoxOf(_listWidget);
        return row.X >= box.X
            && row.Y >= box.Y
            && row.X + row.Width <= box.X + box.Width
            && row.Y + row.Height <= box.Y + box.Height;
    }

    private LaidOutRect TheRectangleOfTheListsPickedRow()
    {
        foreach (var row in _list.RowsShown)
        {
            if (row.Row == _list.SelectedRow)
            {
                return _list.RectangleOf(row);
            }
        }

        Assert.Fail("the picked row was not one of the rows the last layout laid out");
        return default;
    }
}
