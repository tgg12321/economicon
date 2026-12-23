// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The retained tree a screen is laid out in: widgets of any kind in one flat array, each parent's children in
/// one span of it, so laying out walks memory in order and allocates nothing once the tree is built.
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
        _tree = new WidgetTree(GaugeType.RegisteredBesideTheEngines());
    }

    [Test]
    public void Count_ANewTree_IsTheRootAlone()
    {
        Assert.That(_tree.Count, Is.EqualTo(1));
    }

    [Test]
    public void KindOf_TheRoot_IsAColumn()
    {
        Assert.That(_tree.IdOfKind(_tree.KindOf(WidgetTree.Root)), Is.EqualTo(WidgetTree.Column));
    }

    [Test]
    public void KindFor_TheKindsTheEngineLaysOut_AnswersTheSameIndexEveryTime()
    {
        var row = _tree.KindFor(WidgetTree.Row);

        Assert.That(_tree.KindFor(WidgetTree.Row), Is.EqualTo(row));
        Assert.That(_tree.KindFor(WidgetTree.Column), Is.Not.EqualTo(row));
        Assert.That(_tree.KindFor(WidgetTree.Table), Is.Not.EqualTo(_tree.KindFor(WidgetTree.Column)));
    }

    [Test]
    public void KindFor_AKindAModRegistered_AnswersItUnderItsOwnIndex()
    {
        var gauge = _tree.KindFor(GaugeType.Gauge);

        Assert.That(gauge, Is.Not.EqualTo(_tree.KindFor(WidgetTree.Table)));
        Assert.That(_tree.KindFor(GaugeType.Gauge), Is.EqualTo(gauge));
        Assert.That(_tree.IdOfKind(gauge), Is.EqualTo(GaugeType.Gauge));
    }

    [Test]
    public void IdOfKind_AKindNoOneRegistered_Throws()
    {
        Assert.That(() => _tree.IdOfKind(99), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Add_WidgetsOfMixedKinds_ReadsBackEachKindItsStateAndItsChildren()
    {
        var table = new TableWidget(_rows, [10], 4, new FixedAdvanceFontFace(), PixelSize);
        var column = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Column), default);
        var row = _tree.Add(column, _tree.KindFor(WidgetTree.Row), default);
        var held = _tree.Add(row, _tree.KindFor(WidgetTree.Table), default, table);
        var gauge = _tree.Add(row, _tree.KindFor(GaugeType.Gauge), default);

        Assert.That(_tree.Count, Is.EqualTo(5));
        Assert.That(_tree.IdOfKind(_tree.KindOf(column)), Is.EqualTo(WidgetTree.Column));
        Assert.That(_tree.IdOfKind(_tree.KindOf(row)), Is.EqualTo(WidgetTree.Row));
        Assert.That(_tree.IdOfKind(_tree.KindOf(held)), Is.EqualTo(WidgetTree.Table));
        Assert.That(_tree.IdOfKind(_tree.KindOf(gauge)), Is.EqualTo(GaugeType.Gauge));
        Assert.That(_tree.StateOf<TableWidget>(held), Is.SameAs(table));
        Assert.That(_tree.ChildCountOf(WidgetTree.Root), Is.EqualTo(1));
        Assert.That(_tree.ChildOf(WidgetTree.Root, 0), Is.EqualTo(column));
        Assert.That(_tree.ChildCountOf(row), Is.EqualTo(2));
        Assert.That(_tree.ChildOf(row, 0), Is.EqualTo(held));
        Assert.That(_tree.ChildOf(row, 1), Is.EqualTo(gauge));
        Assert.That(_tree.ChildCountOf(gauge), Is.Zero);
    }

    [Test]
    public void Add_UnderAParentWhoseChildrenAreAlreadyFollowedByAnother_Throws()
    {
        var first = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Row), default);
        _tree.Add(first, _tree.KindFor(WidgetTree.Row), default);

        Assert.That(
            () => _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Row), default),
            Throws.InstanceOf<InvalidOperationException>());
    }

    [TestCase(1)]
    [TestCase(-1)]
    public void Add_UnderAWidgetTheTreeHasNot_ThrowsNamingTheWidgetAndTheCount(int parent)
    {
        Assert.That(
            () => _tree.Add(parent, _tree.KindFor(WidgetTree.Row), default),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("1"));
    }

    [Test]
    public void Add_AKindNoOneRegistered_Throws()
    {
        Assert.That(
            () => _tree.Add(WidgetTree.Root, 99, default),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void StateOf_ATableAddedWithoutTheTableItShows_ThrowsNamingTheKind()
    {
        var empty = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Table), default);

        Assert.That(
            () => _tree.StateOf<TableWidget>(empty),
            Throws.InstanceOf<InvalidOperationException>().With.Message.Contains("engine:table"));
    }

    [Test]
    public void StateOf_AKindAskedForTheStateOfAnother_ThrowsNamingBoth()
    {
        var table = new TableWidget(_rows, [10], 4, new FixedAdvanceFontFace(), PixelSize);
        var held = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Table), default, table);

        Assert.That(
            () => _tree.StateOf<TextWidget>(held),
            Throws.InstanceOf<InvalidOperationException>()
                .With.Message.Contains("TableWidget").And.Message.Contains("TextWidget"));
    }

    [Test]
    public void Add_APaddingOrGapBelowZero_ThrowsNamingTheProperty()
    {
        Assert.That(
            () => _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Gap = -1 }),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("Gap"));
        Assert.That(
            () => _tree.Add(
                WidgetTree.Root,
                _tree.KindFor(WidgetTree.Row),
                new WidgetLayout { Padding = new Padding(0, -2, 0, 0) }),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("Padding"));
        Assert.That(
            () => _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Width = -1 }),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("Width"));
    }

    [Test]
    public void RectangleOf_AWidgetTheTreeHasNot_Throws()
    {
        Assert.That(() => _tree.RectangleOf(7), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void ChildOf_AnIndexPastTheChildrenAWidgetHas_Throws()
    {
        Assert.That(() => _tree.ChildOf(WidgetTree.Root, 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void LayOut_AnAreaThatIsNotPositive_Throws()
    {
        Assert.That(() => _tree.LayOut(0, 100), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => _tree.LayOut(100, -1), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void LayOut_ATreeOfOneTable_GivesTheRootAndTheTableTheWholeArea()
    {
        var table = Trees.WithTable(
            _tree, new TableWidget(_rows, [10], 4, new FixedAdvanceFontFace(), PixelSize));

        _tree.LayOut(300, 200);

        Assert.That(_tree.RectangleOf(WidgetTree.Root), Is.EqualTo(new LaidOutRect(0, 0, 300, 200)));
        Assert.That(_tree.RectangleOf(table), Is.EqualTo(new LaidOutRect(0, 0, 300, 200)));
    }

    [Test]
    public void LayOut_AKindThatLaysNoChildrenOut_ThrowsNamingTheWidgetAndTheKind()
    {
        var gauge = _tree.Add(WidgetTree.Root, _tree.KindFor(GaugeType.Gauge), default);
        _tree.Add(gauge, _tree.KindFor(WidgetTree.Row), default);

        Assert.That(
            () => _tree.LayOut(300, 200),
            Throws.InstanceOf<InvalidOperationException>()
                .With.Message.Contains("testmod:gauge").And.Message.Contains("1"));
    }
}
