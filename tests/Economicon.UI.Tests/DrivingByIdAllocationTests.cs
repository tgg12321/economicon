// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What driving a screen by widget ID costs on a screen of a thousand widgets: an agent may click and type
/// every frame, and a host that answers it from the frame thread must not hand the collector anything.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class DrivingByIdAllocationTests
{
    private const int Widgets = 1_000;
    private const int ChildrenPerContainer = 4;
    private const int Screen = 2560;
    private const int PixelSize = 16;
    private const int WarmUpInputs = 20;
    private const int MeasuredInputs = 200;

    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Checkbox),
            new WidgetLayout { Grow = 1 },
            new CheckboxWidget("pause", new FixedAdvanceFontFace(), PixelSize),
            "pause");
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.TextField),
            new WidgetLayout { Grow = 1 },
            new TextFieldWidget(new FixedAdvanceFontFace(), PixelSize),
            "name");
        var kinds = new[] { _tree.KindFor(WidgetTree.Row), _tree.KindFor(WidgetTree.Column) };
        var parents = new List<int> { WidgetTree.Root };
        for (var parent = 0; _tree.Count < Widgets - 2; parent++)
        {
            for (var child = 0; child < ChildrenPerContainer && _tree.Count < Widgets - 2; child++)
            {
                parents.Add(_tree.Add(parents[parent], kinds[parent % kinds.Length], new WidgetLayout { Grow = 1 }));
            }
        }

        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void Click_ACheckboxByIdOnAScreenOfAThousandWidgets_AllocatesNothing()
    {
        var refusal = InputRefusal.NoSuchWidget;

        var allocated = Allocation.Measure(
            WarmUpInputs,
            MeasuredInputs,
            run => refusal = _tree.Click("pause", WidgetLooks.Neutral, run));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(refusal, Is.EqualTo(InputRefusal.None));
        });
    }

    [Test]
    public void Focus_AFieldByIdOnAScreenOfAThousandWidgets_AllocatesNothing()
    {
        var refusal = InputRefusal.NoSuchWidget;

        var allocated = Allocation.Measure(WarmUpInputs, MeasuredInputs, _ => refusal = _tree.Focus("name"));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(refusal, Is.EqualTo(InputRefusal.None));
        });
    }

    [Test]
    public void TypeInto_AFieldByIdOnAScreenOfAThousandWidgets_AllocatesNothing()
    {
        var refusal = InputRefusal.NoSuchWidget;

        var allocated = Allocation.Measure(
            WarmUpInputs, MeasuredInputs, _ => refusal = _tree.TypeInto("name", "a"));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(refusal, Is.EqualTo(InputRefusal.None));
        });
    }

    [Test]
    public void Click_AWidgetNoScreenKnowsOnAScreenOfAThousandWidgets_AllocatesNothing()
    {
        var refusal = InputRefusal.None;

        var allocated = Allocation.Measure(
            WarmUpInputs, MeasuredInputs, run => refusal = _tree.Click("nothing", WidgetLooks.Neutral, run));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(refusal, Is.EqualTo(InputRefusal.NoSuchWidget));
        });
    }
}
