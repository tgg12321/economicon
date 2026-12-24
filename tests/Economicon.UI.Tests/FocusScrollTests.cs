// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a scroll container does when the keyboard reaches a widget it has taken out of sight: a player
/// pressing Tab must see what he has reached, so the container brings it back, and by the least it takes.
/// Four buttons of 20 units sit in a container 40 high, so two of them are always out of view.
/// </summary>
[TestFixture]
internal sealed class FocusScrollTests
{
    private const int PixelSize = 2;
    private const int Screen = 200;
    private const int ButtonHeight = 20;
    private const int Buttons = 4;
    private const int ViewHeight = 2 * ButtonHeight;
    private const int FurthestOffset = (Buttons * ButtonHeight) - ViewHeight;

    private WidgetTree _tree = null!;
    private int _scroll;
    private int _first;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        _scroll = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = ViewHeight });
        _first = AddButtonsTo(_tree, _scroll, Buttons);
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void Focus_AWidgetBelowTheViewOfItsScrollContainer_ScrollsItUpIntoView()
    {
        var before = _tree.ScrollOffsetOf(_scroll);

        _tree.Focus(_first + Buttons - 1);
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.Zero, "the container had not been scrolled");
            Assert.That(_tree.ScrollOffsetOf(_scroll), Is.EqualTo(FurthestOffset));
            Assert.That(
                _tree.RectangleOf(_first + Buttons - 1),
                Is.EqualTo(new LaidOutRect(0, ViewHeight - ButtonHeight, Screen, ButtonHeight)),
                "the focused button sits at the bottom of the view");
        });
    }

    [Test]
    public void Focus_AWidgetAboveTheViewOfItsScrollContainer_ScrollsItBackTowardsTheTop()
    {
        _tree.ScrollTo(_scroll, FurthestOffset);
        _tree.LayOut(Screen, Screen);
        var before = _tree.ScrollOffsetOf(_scroll);

        _tree.Focus(_first);
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(FurthestOffset));
            Assert.That(_tree.ScrollOffsetOf(_scroll), Is.Zero);
            Assert.That(
                _tree.RectangleOf(_first),
                Is.EqualTo(new LaidOutRect(0, 0, Screen, ButtonHeight)),
                "the focused button sits at the top of the view");
        });
    }

    [Test]
    public void Focus_AWidgetTheViewAlreadyShows_LeavesTheOffsetAlone()
    {
        _tree.Focus(_first + 1);

        Assert.That(_tree.ScrollOffsetOf(_scroll), Is.Zero);
    }

    [Test]
    public void FocusTheNext_PastTheBottomOfAScrollContainer_BringsEachWidgetItReachesIntoView()
    {
        _tree.Focus(_first);

        _tree.FocusTheNext();
        _tree.FocusTheNext();
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Focused, Is.EqualTo(_first + 2));
            Assert.That(_tree.ScrollOffsetOf(_scroll), Is.EqualTo(ButtonHeight), "scrolled by one button");
        });
    }

    /// <summary>
    /// Containers one inside the other: bringing the widget into the inner container's view moves it inside
    /// the outer one as well, so the outer container scrolls by what is left and not by what it would have
    /// taken before the inner one moved.
    /// </summary>
    [Test]
    public void Focus_AWidgetInAScrollContainerInsideAnother_ScrollsBothByTheLeastEachTakes()
    {
        var tree = new WidgetTree();
        var outer = tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = ViewHeight });
        tree.Add(outer, tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = ButtonHeight });
        var inner = tree.Add(outer, tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = ViewHeight });
        tree.Add(outer, tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = 3 * ButtonHeight });
        var first = AddButtonsTo(tree, inner, Buttons);
        tree.LayOut(Screen, Screen);

        tree.Focus(first + 2);
        tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(tree.ScrollOffsetOf(inner), Is.EqualTo(ButtonHeight), "the inner container");
            Assert.That(tree.ScrollOffsetOf(outer), Is.EqualTo(ButtonHeight), "the outer container");
            Assert.That(
                tree.RectangleOf(first + 2),
                Is.EqualTo(new LaidOutRect(0, ViewHeight - ButtonHeight, Screen, ButtonHeight)),
                "the focused button is in view of both");
        });
    }

    private static int AddButtonsTo(WidgetTree tree, int container, int buttons)
    {
        var first = WidgetTree.NoWidget;
        for (var button = 0; button < buttons; button++)
        {
            var added = tree.Add(
                container,
                tree.KindFor(WidgetTree.Button),
                new WidgetLayout { Height = ButtonHeight },
                new ButtonWidget("buy", new FixedAdvanceFontFace(), PixelSize));
            if (button == 0)
            {
                first = added;
            }
        }

        return first;
    }
}
