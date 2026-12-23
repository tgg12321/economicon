// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a hold on a widget means once the screen is rebuilt. Clearing the tree frees every index for the next
/// widget added, so anything remembered between frames - what the pointer is over, what is pressed, which row
/// is selected - has to come back as nothing rather than as whichever widget took that index.
/// </summary>
[TestFixture]
internal sealed class WidgetIdentityTests
{
    private const int PixelSize = 2;
    private const int ScreenWidth = 100;
    private const int ScreenHeight = 40;

    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp() => _tree = new WidgetTree();

    [Test]
    public void WidgetOf_AHandleTakenBeforeTheTreeWasCleared_IsNoWidget()
    {
        var before = AButton("buy");
        var held = _tree.HandleOf(before);

        _tree.Clear();
        var after = AButton("sell");

        Assert.Multiple(() =>
        {
            Assert.That(after, Is.EqualTo(before), "the rebuild hands the same index out again");
            Assert.That(_tree.WidgetOf(held), Is.EqualTo(WidgetTree.NoWidget));
        });
    }

    [Test]
    public void WidgetOf_AHandleOnAWidgetTheTreeStillHas_IsThatWidget()
    {
        var button = AButton("buy");

        Assert.That(_tree.WidgetOf(_tree.HandleOf(button)), Is.EqualTo(button));
    }

    [Test]
    public void IsHovered_TheWidgetThatTookAFreedIndexAfterARebuild_IsFalse()
    {
        _tree.ReportHovered(AButton("buy"));

        _tree.Clear();
        var rebuilt = AButton("sell");

        Assert.That(_tree.IsHovered(rebuilt), Is.False);
    }

    [Test]
    public void IsPressed_TheWidgetThatTookAFreedIndexAfterARebuild_IsFalse()
    {
        _tree.ReportPressed(AButton("buy"));

        _tree.Clear();
        var rebuilt = AButton("sell");

        Assert.That(_tree.IsPressed(rebuilt), Is.False);
    }

    [Test]
    public void IsHovered_TheSameWidgetAddedAgainAtTheSameIndex_IsStillFalse()
    {
        var button = AButton("buy");
        var state = _tree.StateOf<ButtonWidget>(button);
        _tree.ReportHovered(button);

        _tree.Clear();
        var rebuilt = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Button), new WidgetLayout { Grow = 1 }, state);

        Assert.That(
            _tree.IsHovered(rebuilt),
            Is.False,
            "the same state in a new widget is a new widget, so the host reports the pointer again");
    }

    [Test]
    public void Clear_ATreeWithWidgetsBelowTheRoot_LeavesTheRootAlone()
    {
        AButton("buy");

        _tree.Clear();

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Count, Is.EqualTo(1));
            Assert.That(_tree.ChildCountOf(WidgetTree.Root), Is.Zero);
            Assert.That(_tree.IdOfKind(_tree.KindOf(WidgetTree.Root)), Is.EqualTo(WidgetTree.Column));
        });
    }

    [Test]
    public void LayOut_AfterARebuild_LaysTheNewWidgetsOut()
    {
        AButton("buy");
        _tree.LayOut(ScreenWidth, ScreenHeight);

        _tree.Clear();
        var rebuilt = AButton("sell");
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.That(
            _tree.RectangleOf(rebuilt), Is.EqualTo(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight)));
    }

    private int AButton(string label) => _tree.Add(
        WidgetTree.Root,
        _tree.KindFor(WidgetTree.Button),
        new WidgetLayout { Grow = 1 },
        new ButtonWidget(label, new FixedAdvanceFontFace(), PixelSize));
}
