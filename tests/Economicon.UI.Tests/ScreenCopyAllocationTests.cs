// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What taking a copy of a screen costs on the frame path. A host may take one every frame, so a warmed copy
/// must touch the heap not at all: the widgets and the characters behind every ID, kind and run of text are
/// written over what the last copy held. A copy that allocated per widget would hitch the frame it is taken
/// on, and a screen that names none of its widgets - every ID derived from its place in the tree - must cost
/// no more than one that names them all.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ScreenCopyAllocationTests
{
    private const int PixelSize = 2;
    private const int Screen = 400;
    private const int RowHeight = 4;
    private const int WarmUpCopies = 20;
    private const int MeasuredCopies = 200;
    private const int Widgets = ScreenCopy.DefaultLimit;

    private readonly ScreenCopy _copy = new();

    [Test]
    public void Take_TheSameScreenAgainAfterWarmUp_AllocatesNothing()
    {
        var tree = AScreen(named: true);

        var allocated = Allocation.Measure(WarmUpCopies, MeasuredCopies, _ => _copy.Take(tree, frame: 1));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_copy.Count, Is.EqualTo(Widgets));
        });
    }

    [Test]
    public void Take_AScreenWhoseWidgetsAreAllNamedByTheirPlaceInTheTree_AllocatesNothing()
    {
        var tree = AScreen(named: false);

        var allocated = Allocation.Measure(WarmUpCopies, MeasuredCopies, _ => _copy.Take(tree, frame: 1));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_copy.IdOf(Widgets - 1).ToString(), Does.StartWith("/"));
        });
    }

    private static WidgetTree AScreen(bool named)
    {
        var tree = new WidgetTree();
        var row = tree.KindFor(WidgetTree.Row);
        var button = tree.KindFor(WidgetTree.Button);
        var face = new FixedAdvanceFontFace();
        var holder = tree.Add(
            WidgetTree.Root, row, new WidgetLayout { Height = RowHeight }, id: named ? "holder" : null);
        for (var widget = 2; widget < Widgets; widget++)
        {
            tree.Add(
                holder,
                button,
                new WidgetLayout { Height = RowHeight },
                new ButtonWidget("buy", face, PixelSize),
                named ? $"buy-{widget}" : null);
        }

        tree.LayOut(Screen, Screen);
        return tree;
    }
}
