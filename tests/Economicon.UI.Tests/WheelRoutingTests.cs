// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Which scroll container a wheel notch turns when one sits inside another: a list 20 units tall holding 60
/// units of rows, inside a page 60 units tall holding that list and 60 more units below it, so both can
/// scroll and each has an end to reach. The pointer is over the list, which is where the two disagree.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class WheelRoutingTests
{
    private const int Screen = 100;
    private const int PageHeight = 60;
    private const int ListHeight = 20;
    private const int RowHeight = 20;
    private const int Rows = 3;
    private const int ListFurthest = (Rows * RowHeight) - ListHeight;
    private const int PageContent = ListHeight + PageHeight;
    private const int PageFurthest = PageContent - PageHeight;
    private const int Step = 10;
    private const int WarmUpTests = 20;
    private const int MeasuredTests = 2_000;

    /// <summary>A point inside the list, which sits at the top of the page.</summary>
    private static readonly (int X, int Y) OverTheList = (10, 10);

    /// <summary>A point below the page, where the screen holds nothing that scrolls.</summary>
    private static readonly (int X, int Y) BelowThePage = (10, 80);

    private WidgetTree _tree = null!;
    private int _page;
    private int _list;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _tree.Restyle(Themes.Resolved(
            Themes.Style(WidgetTree.Scroll, $"\"wheelStep\": {{ \"pixels\": {Step} }}")));
        var scroll = _tree.KindFor(WidgetTree.Scroll);
        var row = _tree.KindFor(WidgetTree.Row);
        _page = _tree.Add(WidgetTree.Root, scroll, new WidgetLayout { Height = PageHeight });
        _list = _tree.Add(_page, scroll, new WidgetLayout { Height = ListHeight });
        _tree.Add(_page, row, new WidgetLayout { Height = PageHeight });
        for (var added = 0; added < Rows; added++)
        {
            _tree.Add(_list, row, new WidgetLayout { Height = RowHeight });
        }

        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void ReportPointer_TheWheelOverAListInsideAPage_ScrollsTheListAlone()
    {
        Turn(OverTheList, -1);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.ScrollOffsetOf(_list), Is.EqualTo(Step));
            Assert.That(_tree.ScrollOffsetOf(_page), Is.Zero);
        });
    }

    [Test]
    public void ReportPointer_TheWheelOverAListAlreadyAtItsBottom_ScrollsThePageAroundIt()
    {
        _tree.ScrollTo(_list, ListFurthest);
        _tree.LayOut(Screen, Screen);

        Turn(OverTheList, -1);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.ScrollOffsetOf(_page), Is.EqualTo(Step));
            Assert.That(_tree.ScrollOffsetOf(_list), Is.EqualTo(ListFurthest), "the list had nowhere left to go");
        });
    }

    [Test]
    public void ReportPointer_TheWheelBackOverAListAlreadyAtItsTop_ScrollsThePageAroundIt()
    {
        _tree.ScrollTo(_page, PageFurthest);
        _tree.LayOut(Screen, Screen);

        Turn(OverTheList, 1);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.ScrollOffsetOf(_page), Is.EqualTo(PageFurthest - Step));
            Assert.That(_tree.ScrollOffsetOf(_list), Is.Zero, "the list was already at its top");
        });
    }

    [Test]
    public void ReportPointer_TheWheelWhereNothingScrolls_ScrollsNothing()
    {
        Turn(BelowThePage, -1);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.ScrollOffsetOf(_page), Is.Zero);
            Assert.That(_tree.ScrollOffsetOf(_list), Is.Zero);
        });
    }

    [Test]
    public void ReportPointer_TheWheelOverAListItScrolls_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpTests, MeasuredTests, _ => Turn(OverTheList, -1));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_tree.ScrollOffsetOf(_list), Is.EqualTo(ListFurthest), "the turns reached the list");
            Assert.That(_tree.ScrollOffsetOf(_page), Is.Not.Zero, "and then the page the list sits in");
        });
    }

    private void Turn((int X, int Y) at, int notches) =>
        _tree.ReportPointer(new PointerFrame(at.X, at.Y) { WheelNotches = notches });
}
