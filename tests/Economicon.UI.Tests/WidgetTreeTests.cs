// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The retained tree a screen is laid out in: widgets in one flat array, each parent's children in one span
/// of it, so laying out walks memory in order and allocates nothing once the tree is built.
/// </summary>
public class WidgetTreeTests
{
    // The rows here are four high, and the face's line height is three pixel sizes, so one is what fits.
    private const int PixelSize = 1;

    private WrittenRows _rows = null!;
    private WidgetTree _tree = null!;

    [SetUp]
    public void SetUp()
    {
        _rows = new WrittenRows([new string[2]]);
        _tree = new WidgetTree();
    }

    [Test]
    public void Count_ANewTree_IsTheRootAlone()
    {
        Assert.That(_tree.Count, Is.EqualTo(1));
    }

    [Test]
    public void AddTable_UnderTheRoot_AnswersTheWidgetItAdded()
    {
        var table = _tree.AddTable(
            WidgetTree.Root, new TableWidget(_rows, [10], 4, new FixedAdvanceFontFace(), PixelSize));

        Assert.That(table, Is.EqualTo(1));
        Assert.That(_tree.Count, Is.EqualTo(2));
    }

    [Test]
    public void LayOut_ATreeOfOneTable_GivesTheRootAndTheTableTheWholeArea()
    {
        var table = _tree.AddTable(
            WidgetTree.Root, new TableWidget(_rows, [10], 4, new FixedAdvanceFontFace(), PixelSize));

        _tree.LayOut(300, 200);

        Assert.That(_tree.RectangleOf(WidgetTree.Root), Is.EqualTo(new LaidOutRect(0, 0, 300, 200)));
        Assert.That(_tree.RectangleOf(table), Is.EqualTo(new LaidOutRect(0, 0, 300, 200)));
    }

    [Test]
    public void AddTable_UnderAParentWhoseChildrenAreAlreadyFollowedByAnother_Throws()
    {
        var first = _tree.AddTable(
            WidgetTree.Root, new TableWidget(_rows, [10], 4, new FixedAdvanceFontFace(), PixelSize));
        _tree.AddTable(first, new TableWidget(_rows, [10], 4, new FixedAdvanceFontFace(), PixelSize));

        Assert.That(
            () => _tree.AddTable(
                WidgetTree.Root, new TableWidget(_rows, [10], 4, new FixedAdvanceFontFace(), PixelSize)),
            Throws.InstanceOf<InvalidOperationException>());
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void AddTable_UnderAWidgetTheTreeHasNot_ThrowsNamingTheWidgetAndTheCount(int parent)
    {
        Assert.That(
            () => _tree.AddTable(parent, new TableWidget(_rows, [10], 4, new FixedAdvanceFontFace(), PixelSize)),
            Throws.InstanceOf<ArgumentOutOfRangeException>()
                .With.Message.Contains("1"));
    }

    [Test]
    public void RectangleOf_AWidgetTheTreeHasNot_Throws()
    {
        Assert.That(() => _tree.RectangleOf(7), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void LayOut_AnAreaThatIsNotPositive_Throws()
    {
        Assert.That(() => _tree.LayOut(0, 100), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => _tree.LayOut(100, -1), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }
}
