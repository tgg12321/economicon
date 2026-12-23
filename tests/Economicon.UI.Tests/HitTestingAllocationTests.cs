// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a hit test costs on a screen the size of the <c>layout-load</c> scene: 1,000 widgets nested in rows
/// and columns. Hit testing walks the tree the way drawing does, so it reads every widget the clips do not
/// rule out, and it must do that without touching the heap however often the mouse moves.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class HitTestingAllocationTests
{
    private const int Widgets = 1_000;
    private const int ChildrenPerContainer = 4;
    private const int Screen = 2560;
    private const int WarmUpTests = 20;
    private const int MeasuredTests = 2_000;

    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        var kinds = new[] { _tree.KindFor(WidgetTree.Row), _tree.KindFor(WidgetTree.Column) };
        var parents = new List<int> { WidgetTree.Root };
        for (var parent = 0; _tree.Count < Widgets; parent++)
        {
            for (var child = 0; child < ChildrenPerContainer && _tree.Count < Widgets; child++)
            {
                parents.Add(_tree.Add(parents[parent], kinds[parent % kinds.Length], new WidgetLayout { Grow = 1 }));
            }
        }

        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void ReportPointer_OverAScreenOfAThousandWidgets_AllocatesNothing()
    {
        var clicked = WidgetTree.NoWidget;

        // Pressing and turning the wheel in the same frame is the dearest one: it walks the tree for the
        // widget the press lands on, and again for the container the notch belongs to.
        var allocated = Allocation.Measure(
            WarmUpTests,
            MeasuredTests,
            run => clicked = _tree.ReportPointer(
                new PointerFrame(run % Screen, 7) { WentDown = true, IsDown = true, WheelNotches = 1 },
                WidgetLooks.Neutral));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(clicked, Is.EqualTo(WidgetTree.NoWidget), "a press alone is no click");
        });
    }

    [Test]
    public void WidgetUnder_OverAScreenOfAThousandWidgets_AllocatesNothing()
    {
        var found = WidgetTree.NoWidget;
        var allocated = Allocation.Measure(WarmUpTests, MeasuredTests, run => found = _tree.WidgetUnder(run % Screen, 7));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(found, Is.Not.EqualTo(WidgetTree.NoWidget), "the measured point was over the screen");
        });
    }
}
