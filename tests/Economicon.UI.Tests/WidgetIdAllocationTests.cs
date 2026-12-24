// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What looking a widget up by its ID costs on a screen the size of a loaded one: 2,000 widgets, in rows
/// inside rows, half of them named by the screen and half left to the place in the tree. An agent's step
/// looks a widget up on the frame path before it reports a click there, so neither kind of ID may touch the
/// heap however many steps a script takes.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class WidgetIdAllocationTests
{
    private const int Widgets = 2_000;
    private const int ChildrenPerContainer = 4;
    private const int WarmUpLookups = 20;
    private const int MeasuredLookups = 2_000;

    /// <summary>The ID of the last widget the screen named, which is the deepest one a lookup walks to.</summary>
    private string _named = null!;

    /// <summary>That same widget's place in the tree, which the screen did not name it by.</summary>
    private string _place = null!;

    private WidgetTree _tree = null!;
    private int _widget;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        var row = _tree.KindFor(WidgetTree.Row);
        var containers = new List<int> { WidgetTree.Root };
        for (var container = 0; _tree.Count < Widgets; container++)
        {
            for (var child = 0; child < ChildrenPerContainer && _tree.Count < Widgets; child++)
            {
                // Every other container is named by the screen, so both kinds of ID are on one screen just
                // as a screen built partly in code and partly from a layout file has them.
                var id = _tree.Count % 2 == 0 ? $"widget-{_tree.Count}" : null;
                _widget = _tree.Add(containers[container], row, new WidgetLayout { Grow = 1 }, id: id);
                containers.Add(_widget);
                if (id is not null)
                {
                    _named = id;
                    _place = _tree.IdOf(_widget);
                }
            }
        }
    }

    [Test]
    public void WidgetOf_AnIdTheScreenGaveOverATwoThousandWidgetScreen_AllocatesNothing()
    {
        var found = WidgetTree.NoWidget;
        var allocated = Allocation.Measure(
            WarmUpLookups, MeasuredLookups, _ => found = _tree.WidgetOf(_named));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(found, Is.Not.EqualTo(WidgetTree.NoWidget), "the lookup kept finding the widget");
        });
    }

    [Test]
    public void WidgetOf_APlaceInTheTreeOverATwoThousandWidgetScreen_AllocatesNothing()
    {
        var found = WidgetTree.NoWidget;
        var allocated = Allocation.Measure(
            WarmUpLookups, MeasuredLookups, _ => found = _tree.WidgetOf(_place));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(found, Is.Not.EqualTo(WidgetTree.NoWidget), "the lookup kept finding the widget");
        });
    }

    [Test]
    public void WidgetOf_AnIdNoWidgetOfATwoThousandWidgetScreenHas_AllocatesNothing()
    {
        var allocated = Allocation.Measure(
            WarmUpLookups, MeasuredLookups, _ => _tree.WidgetOf("nobody"));

        Assert.That(allocated, Is.Zero);
    }
}
