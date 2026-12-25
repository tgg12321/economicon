// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using Economicon.UI;
using Economicon.UI.Tests;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// The whole chain a navigation key travels in a running host: the system reports the key, the bindings the
/// engine's navigation pack declared say which action it is, and the screen moves. No test here names a
/// navigation key - each is read off the loaded bindings - which is what proves a pack is what decides them.
/// </summary>
// One App may exist at a time and SDL's state is process-wide, so this fixture never runs beside another.
[NonParallelizable]
internal sealed class NavigationKeyTests
{
    private const int PixelSize = 2;
    private const int RowHeight = 4;

    /// <summary>The rows the list's box shows, fewer than the source has, so moving down has to scroll.</summary>
    private const int RowsShown = 3;

    private static readonly object[] Rows =
        [new[] { "one", "two", "three", "four", "five", "six", "seven", "eight" }];

    private WidgetScreen _screen = null!;
    private ListWidget _rows = null!;
    private CheckboxWidget _box = null!;
    private int _list;
    private int _checkbox;

    [SetUp]
    public void BuildTheScreen()
    {
        var face = new FixedAdvanceFontFace();
        _rows = new ListWidget(new WrittenRows(Rows), RowHeight, face, PixelSize);
        _box = new CheckboxWidget("wanted", face, PixelSize);
        _screen = new WidgetScreen(tree =>
        {
            _list = tree.Add(
                WidgetTree.Root,
                tree.KindFor(WidgetTree.List),
                new WidgetLayout { Height = RowsShown * RowHeight },
                _rows,
                id: "list");
            _checkbox = tree.Add(
                WidgetTree.Root,
                tree.KindFor(WidgetTree.Checkbox),
                new WidgetLayout { Height = RowHeight },
                _box,
                id: "checkbox");
            return _list;
        });
    }

    [TearDown]
    public void DisposeTheScreen() => _screen.Dispose();

    [Test]
    public void TheKeyBoundToMovingTheFocusOn_GivesTheKeyboardToTheFirstWidgetOfTheScreen()
    {
        _screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        Assert.That(_screen.Tree.Focused, Is.EqualTo(_list));
    }

    [Test]
    public void TheKeyBoundToMovingDownWhileAListHoldsTheKeyboard_PicksItsFirstRow()
    {
        _screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        _screen.PressTheKeyBoundTo(NavigationAction.MoveDown);

        Assert.That(_rows.SelectedRow, Is.Zero);
    }

    /// <summary>
    /// The repeats are the system's own, read off the ordered buffer of the frame they arrived in, and not a
    /// timer of the interface's: a key held down over one frame moves the list once per event in it.
    /// </summary>
    [Test]
    public void TheKeyBoundToMovingDownHeldDownForThreeRepeats_MovesTheListOneRowPerRepeat()
    {
        _screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        _screen.HoldTheKeyBoundTo(NavigationAction.MoveDown, repeats: 3);

        Assert.That(_rows.SelectedRow, Is.EqualTo(3), "the press and its three repeats");
    }

    [Test]
    public void TheKeyBoundToMovingDownHeldOverTwoFramesOfRepeats_KeepsMovingTheList()
    {
        _screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);
        _screen.HoldTheKeyBoundTo(NavigationAction.MoveDown, repeats: 2);

        _screen.RepeatTheHeldKeyBoundTo(NavigationAction.MoveDown, repeats: 2);

        Assert.That(_rows.SelectedRow, Is.EqualTo(4));
    }

    /// <summary>
    /// A row reached by a held key is a row the screen really shows: the list scrolled until it was inside
    /// the box the frame laid out, so the pixels of that frame hold it.
    /// </summary>
    [Test]
    public void AKeyHeldPastTheRowsTheListShows_LeavesTheRowItReachedInsideTheBox()
    {
        _screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        _screen.HoldTheKeyBoundTo(NavigationAction.MoveDown, repeats: RowsShown + 1);

        Assert.Multiple(() =>
        {
            Assert.That(_rows.SelectedRow, Is.EqualTo(RowsShown + 1));
            Assert.That(TheListsBoxHoldsThePickedRow(), Is.True);
        });
    }

    [Test]
    public void TheKeyBoundToTheLastRow_PicksTheLastRowOfTheSourceAndShowsIt()
    {
        _screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        _screen.PressTheKeyBoundTo(NavigationAction.MoveToTheLast);

        Assert.Multiple(() =>
        {
            Assert.That(_rows.SelectedRow, Is.EqualTo(_rows.Rows.RowCount - 1));
            Assert.That(TheListsBoxHoldsThePickedRow(), Is.True);
        });
    }

    /// <summary>
    /// The same key with a modifier held is another action: the pack binds moving the focus back to the key
    /// moving it on is bound to, named with a modifier, and only that action fires.
    /// </summary>
    [Test]
    public void TheKeyBoundToMovingTheFocusBackWithItsModifierHeld_MovesTheKeyboardBackAndNotOn()
    {
        _screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);
        _screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        _screen.PressTheKeyBoundTo(NavigationAction.FocusThePrevious, Key.LeftShift);

        Assert.That(_screen.Tree.Focused, Is.EqualTo(_list));
    }

    [Test]
    public void TheKeyBoundToActivatingWhileACheckboxHoldsTheKeyboard_TurnsItOn()
    {
        _screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);
        _screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        _screen.PressTheKeyBoundTo(NavigationAction.Activate);

        Assert.Multiple(() =>
        {
            Assert.That(_screen.Tree.Focused, Is.EqualTo(_checkbox), "the checkbox holds the keyboard");
            Assert.That(_box.Checked, Is.True);
        });
    }

    /// <summary>
    /// What an agent reads of a frame of keys without a window: the widget the keyboard belonged to as the
    /// frame ended.
    /// </summary>
    [Test]
    public void TheFrameJsonAfterAKeyMovedTheFocus_NamesTheWidgetTheKeyboardReached()
    {
        _screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        Assert.That(_screen.FrameJson(), Does.Contain($"\"focusedWidget\":{_list}"));
    }

    [Test]
    public void AKeyTheNavigationPackBindsNothingTo_LeavesTheKeyboardWhereItWas()
    {
        _screen.PressTheKeyBoundTo(NavigationAction.FocusTheNext);

        _screen.PressAKeyNothingNavigatesBy();

        Assert.That(_screen.Tree.Focused, Is.EqualTo(_list));
    }

    private bool TheListsBoxHoldsThePickedRow()
    {
        var box = _screen.Tree.ContentBoxOf(_list);
        foreach (var row in _rows.RowsShown)
        {
            if (row.Row != _rows.SelectedRow)
            {
                continue;
            }

            var rectangle = _rows.RectangleOf(row);
            return rectangle.Y >= box.Y && rectangle.Y + rectangle.Height <= box.Y + box.Height;
        }

        return false;
    }
}
