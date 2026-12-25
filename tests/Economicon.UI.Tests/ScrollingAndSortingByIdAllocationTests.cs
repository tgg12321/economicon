// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What scrolling and sorting by widget ID cost on a screen of a thousand widgets, and what reading a page of
/// a table's rows costs past the ones on screen. An agent may do any of them every frame, and a host that
/// answers it from the frame thread must hand the collector nothing.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ScrollingAndSortingByIdAllocationTests
{
    private const int Widgets = 1_000;
    private const int ChildrenPerContainer = 4;
    private const int Screen = 2560;
    private const int PixelSize = 16;
    private const int RowHeight = 20;
    private const int SourceRows = 400;
    private const int WarmUpInputs = 20;
    private const int MeasuredInputs = 200;

    private static readonly int[] ColumnWidths = [40, 40];
    private static readonly string[] ColumnHeaders = ["name", "price"];

    private WidgetTree _tree = null!;
    private ScreenCopy _copy = null!;

    [SetUp]
    public void SetUp()
    {
        var names = new string[SourceRows];
        var prices = new long[SourceRows];
        for (var row = 0; row < SourceRows; row++)
        {
            names[row] = "good";
            prices[row] = SourceRows - row;
        }

        _tree = new WidgetTree();
        _tree.Restyle(Themes.Resolved(
            Themes.Style(WidgetTree.Scroll, $"\"wheelStep\": {{ \"pixels\": {RowHeight} }}"),
            Themes.Style(WidgetTree.Table, $"\"wheelStep\": {{ \"pixels\": {RowHeight} }}")));
        _copy = new ScreenCopy();
        // A widget's children are one run of the tree's order, so every child of the root is added before
        // anything is added under one of them.
        var page = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Scroll),
            new WidgetLayout { Height = RowHeight },
            null,
            id: "page");
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Height = 4 * RowHeight },
            new TableWidget(
                new WrittenRows([names, prices]),
                ColumnWidths,
                RowHeight,
                new FixedAdvanceFontFace(),
                PixelSize,
                ColumnHeaders),
            id: "goods");
        var filling = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Column), new WidgetLayout { Grow = 1 });
        _tree.Add(page, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = Screen });

        var kinds = new[] { _tree.KindFor(WidgetTree.Row), _tree.KindFor(WidgetTree.Column) };
        var parents = new List<int> { filling };
        for (var parent = 0; _tree.Count < Widgets; parent++)
        {
            for (var child = 0; child < ChildrenPerContainer && _tree.Count < Widgets; child++)
            {
                parents.Add(
                    _tree.Add(parents[parent], kinds[parent % kinds.Length], new WidgetLayout { Grow = 1 }));
            }
        }

        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void ScrollBy_AContainerByIdOnAScreenOfAThousandWidgets_AllocatesNothing()
    {
        var refusal = InputRefusal.NoSuchWidget;

        // The notches alternate, so the container never runs out of room and every run does the same work.
        var allocated = Allocation.Measure(
            WarmUpInputs,
            MeasuredInputs,
            run => refusal = _tree.ScrollBy("page", run % 2 == 0 ? -1 : 1, run));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(refusal, Is.EqualTo(InputRefusal.None));
        });
    }

    [Test]
    public void SortBy_ATablesColumnByIdOnAScreenOfAThousandWidgets_AllocatesNothing()
    {
        var refusal = InputRefusal.NoSuchWidget;

        var allocated = Allocation.Measure(
            WarmUpInputs, MeasuredInputs, run => refusal = _tree.SortBy("goods", 1, run));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(refusal, Is.EqualTo(InputRefusal.None));
        });
    }

    [Test]
    public void ScrollBy_AWidgetNothingScrollsAroundOnAScreenOfAThousandWidgets_AllocatesNothing()
    {
        var refusal = InputRefusal.None;

        var allocated = Allocation.Measure(
            WarmUpInputs, MeasuredInputs, run => refusal = _tree.ScrollBy("/2", -1, run));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(refusal, Is.EqualTo(InputRefusal.TakesNoWheel));
        });
    }

    [Test]
    public void Take_APageOfATablesRowsPastTheOnesOnScreen_AllocatesNothing()
    {
        var allocated = Allocation.Measure(
            WarmUpInputs,
            MeasuredInputs,
            _ => _copy.Take(_tree, frame: 1, fromRow: SourceRows / 2, rowLimit: ScreenCopy.DefaultRowLimit));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_copy.RowsHeldOf(_tree.WidgetOf("goods")), Is.EqualTo(ScreenCopy.DefaultRowLimit));
        });
    }
}
