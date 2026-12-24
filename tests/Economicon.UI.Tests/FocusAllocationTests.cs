// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What moving the focus costs on a screen the size of a loaded one: 1,000 widgets, half of them buttons, in
/// rows inside rows. Tab is pressed on the frame path like any other key, so walking the order and marking
/// the widget it reaches must not touch the heap however long a player holds Tab down.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class FocusAllocationTests
{
    private const int Widgets = 1_000;
    private const int ChildrenPerContainer = 4;
    private const int PixelSize = 2;
    private const int Screen = 2560;
    private const int WarmUpMoves = 20;
    private const int MeasuredMoves = 2_000;

    private WidgetTree _tree = null!;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        var row = _tree.KindFor(WidgetTree.Row);
        var button = _tree.KindFor(WidgetTree.Button);
        var face = new FixedAdvanceFontFace();
        var containers = new List<int> { WidgetTree.Root };
        for (var container = 0; _tree.Count < Widgets; container++)
        {
            for (var child = 0; child < ChildrenPerContainer && _tree.Count < Widgets; child++)
            {
                // Every other child is a button, so the order has stops to find and widgets to walk past.
                // Only the rows hold children: a button is a leaf, and adding one under it is refused.
                if (child % 2 == 0)
                {
                    containers.Add(_tree.Add(containers[container], row, new WidgetLayout { Grow = 1 }));
                }
                else
                {
                    _tree.Add(
                        containers[container],
                        button,
                        new WidgetLayout { Grow = 1 },
                        new ButtonWidget("buy", face, PixelSize));
                }
            }
        }

        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void FocusTheNext_RoundAScreenOfAThousandWidgets_AllocatesNothing()
    {
        var reached = false;
        var allocated = Allocation.Measure(WarmUpMoves, MeasuredMoves, _ => reached = _tree.FocusTheNext());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(reached, Is.True, "the walk kept finding stops rather than running out");
        });
    }

    [Test]
    public void FocusThePrevious_RoundAScreenOfAThousandWidgets_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpMoves, MeasuredMoves, _ => _tree.FocusThePrevious());

        Assert.That(allocated, Is.Zero);
    }
}
