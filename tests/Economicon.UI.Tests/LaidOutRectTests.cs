// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The geometry hit testing and clipping are built from. A rectangle is half open: it holds the units on its
/// left and top edges and not those on its right and bottom, so two widgets that share an edge do not both
/// claim the units along it.
/// </summary>
public class LaidOutRectTests
{
    private static readonly LaidOutRect Box = new(10, 20, 30, 40);

    [TestCase(10, 20, ExpectedResult = true, TestName = "Contains_TheTopLeftUnit_IsInside")]
    [TestCase(39, 59, ExpectedResult = true, TestName = "Contains_TheLastUnitInside_IsInside")]
    [TestCase(40, 59, ExpectedResult = false, TestName = "Contains_TheRightEdge_IsOutside")]
    [TestCase(39, 60, ExpectedResult = false, TestName = "Contains_TheBottomEdge_IsOutside")]
    [TestCase(9, 20, ExpectedResult = false, TestName = "Contains_LeftOfTheLeftEdge_IsOutside")]
    [TestCase(10, 19, ExpectedResult = false, TestName = "Contains_AboveTheTopEdge_IsOutside")]
    public bool Contains_APoint_SaysWhetherTheRectangleHoldsIt(int x, int y) => Box.Contains(x, y);

    [Test]
    public void Contains_AnyPoint_OfARectangleOfNoSize_IsOutside() =>
        Assert.That(new LaidOutRect(10, 20, 0, 0).Contains(10, 20), Is.False);

    [Test]
    public void Overlaps_ARectangleThatOnlyTouchesTheRightEdge_IsFalse() =>
        Assert.That(Box.Overlaps(new LaidOutRect(40, 20, 10, 40)), Is.False);

    [Test]
    public void Overlaps_ARectangleThatReachesOverTheRightEdge_IsTrue() =>
        Assert.That(Box.Overlaps(new LaidOutRect(39, 20, 10, 40)), Is.True);

    [Test]
    public void Overlaps_ARectangleAroundThisOne_IsTrue() =>
        Assert.That(Box.Overlaps(new LaidOutRect(0, 0, 100, 100)), Is.True);

    [Test]
    public void Overlaps_ARectangleOfNoSizeInsideThisOne_IsFalse() =>
        Assert.That(Box.Overlaps(new LaidOutRect(20, 30, 0, 10)), Is.False);

    [Test]
    public void IntersectedWith_ARectangleOverTheBottomRightCorner_IsTheCornerTheyShare() =>
        Assert.That(
            Box.IntersectedWith(new LaidOutRect(30, 50, 100, 100)), Is.EqualTo(new LaidOutRect(30, 50, 10, 10)));

    [Test]
    public void IntersectedWith_ARectangleAroundThisOne_IsThisOne() =>
        Assert.That(Box.IntersectedWith(new LaidOutRect(0, 0, 100, 100)), Is.EqualTo(Box));

    [Test]
    public void IntersectedWith_ARectangleItDoesNotReach_HasNoSizeAndSoHoldsNothing()
    {
        var apart = Box.IntersectedWith(new LaidOutRect(100, 100, 10, 10));

        Assert.Multiple(() =>
        {
            Assert.That(apart.Width, Is.Zero);
            Assert.That(apart.Height, Is.Zero);
            Assert.That(apart.Overlaps(Box), Is.False);
        });
    }
}
