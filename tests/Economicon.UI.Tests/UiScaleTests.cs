// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The one step from logical units to pixels: an exact ratio, so that 4/3 is 4/3 on every machine, and a
/// rounding rule that rounds each absolute edge once, so that two widgets sharing a logical edge share its
/// pixel too.
/// </summary>
public class UiScaleTests
{
    [Test]
    public void OfRatio_ARatioWithAFactorInCommon_AnswersItInLowestTerms()
    {
        // 4/3 for the display times 5/4 for the player is 20/12, which is 5/3: the same scale, and the
        // smallest numbers it needs, so that two scales that mean the same compare equal.
        var scale = UiScale.OfRatio(20, 12);

        Assert.That(scale.Numerator, Is.EqualTo(5));
        Assert.That(scale.Denominator, Is.EqualTo(3));
        Assert.That(scale, Is.EqualTo(UiScale.OfRatio(5, 3)));
    }

    [Test]
    public void OfRatio_ANumeratorOrDenominatorAtOrBelowZero_Throws()
    {
        Assert.That(() => UiScale.OfRatio(0, 3), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => UiScale.OfRatio(4, 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => UiScale.OfRatio(-4, 3), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Of_ADisplayScaleAFloatCannotHoldExactly_AnswersTheRatioItMeant()
    {
        // A display 4/3 of the way up reaches SDL as 1.3333334f. Held as that float times a numerator it
        // would drift by a pixel every few hundred units; as 4/3 it never drifts at all.
        var scale = UiScale.Of(4f / 3f, 100);

        Assert.That(scale, Is.EqualTo(UiScale.OfRatio(4, 3)));
    }

    [Test]
    public void Of_ADisplayScaleAndAPlayerMultiplier_IsTheOneTimesTheOther()
    {
        var scale = UiScale.Of(4f / 3f, 125);

        Assert.That(scale, Is.EqualTo(UiScale.OfRatio(5, 3)));
    }

    [TestCase(1f, 100, 1, 1)]
    [TestCase(1.25f, 100, 5, 4)]
    [TestCase(1.5f, 100, 3, 2)]
    [TestCase(2f, 100, 2, 1)]
    [TestCase(1f, 125, 5, 4)]
    public void Of_TheScalesADisplayAndAPlayerReallyGive_AnswersThemExactly(
        float displayScale, int percent, int numerator, int denominator)
    {
        Assert.That(UiScale.Of(displayScale, percent), Is.EqualTo(UiScale.OfRatio(numerator, denominator)));
    }

    [TestCase(50)]
    [TestCase(300)]
    public void Of_APlayerMultiplierAtEitherEndOfItsRange_IsAllowed(int percent)
    {
        Assert.That(UiScale.Of(1f, percent).Numerator, Is.GreaterThan(0));
    }

    [TestCase(49)]
    [TestCase(301)]
    public void Of_APlayerMultiplierOutsideItsRange_ThrowsNamingTheRange(int percent)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => UiScale.Of(1f, percent));

        Assert.That(thrown!.Message, Does.Contain("50").And.Contain("300"));
    }

    [TestCase(0f)]
    [TestCase(-1f)]
    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    [TestCase(0.0005f)]
    public void Of_ADisplayScaleNoDisplayCouldHave_ThrowsNamingTheDisplayScale(float displayScale)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => UiScale.Of(displayScale, 100));

        Assert.That(thrown!.ParamName, Is.EqualTo("displayScale"));
    }

    [Test]
    public void PixelsOf_ALogicalEdge_RoundsItToTheNearestPixel()
    {
        var scale = UiScale.OfRatio(4, 3);

        // 25 logical units is 33 1/3 pixels and 50 is 66 2/3, so the one rounds down and the other up.
        Assert.That(scale.PixelsOf(0), Is.EqualTo(0));
        Assert.That(scale.PixelsOf(25), Is.EqualTo(33));
        Assert.That(scale.PixelsOf(50), Is.EqualTo(67));
        Assert.That(scale.PixelsOf(75), Is.EqualTo(100));
    }

    [Test]
    public void PixelsOf_AnEdgeAboveTheScreen_RoundsTheSameWayAsOneBelowIt()
    {
        // A scrolled row keeps its whole height, so an edge may be negative. Half a pixel goes upwards on
        // both sides of zero, so a row scrolled out and back lands on the same pixel it left.
        var scale = UiScale.OfRatio(1, 2);

        Assert.That(scale.PixelsOf(1), Is.EqualTo(1));
        Assert.That(scale.PixelsOf(-1), Is.EqualTo(0));
        Assert.That(scale.PixelsOf(-3), Is.EqualTo(-1));
    }

    [Test]
    public void PixelsOf_TwoRectanglesSharingALogicalEdge_GivesThemTheSamePixelEdge()
    {
        var scale = UiScale.OfRatio(4, 3);

        var above = scale.PixelsOf(new LaidOutRect(0, 0, 100, 25));
        var below = scale.PixelsOf(new LaidOutRect(0, 25, 100, 25));

        // Neither a gap nor an overlap: the shared edge at 25 is rounded once and both rectangles use it.
        Assert.That(above.Y + above.Height, Is.EqualTo(below.Y));
        Assert.That(above, Is.EqualTo(new LaidOutRect(0, 0, 133, 33)));
        Assert.That(below, Is.EqualTo(new LaidOutRect(0, 33, 133, 34)));
    }

    [Test]
    public void PixelsOf_ARectangleWhoseSizeWouldRoundTheOtherWay_TakesItsSizeFromItsEdges()
    {
        var scale = UiScale.OfRatio(4, 3);

        // 320 logical units is 426 2/3 pixels, which on its own always rounds to 427. Between the rounded
        // edges 1920 -> 2560 and 2240 -> 2987 it is 427, but between 1280 -> 1707 and 1600 -> 2133 it is 426.
        Assert.That(scale.PixelsOf(new LaidOutRect(1920, 0, 320, 10)).Width, Is.EqualTo(427));
        Assert.That(scale.PixelsOf(new LaidOutRect(1280, 0, 320, 10)).Width, Is.EqualTo(426));
    }

    [Test]
    public void LogicalOf_ATargetWhoseSizeIsNotAWholeNumberOfUnits_RoundsDownSoItFits()
    {
        Assert.That(UiScale.OfRatio(4, 3).LogicalOf(1440), Is.EqualTo(1080));
        Assert.That(UiScale.OfRatio(2, 1).LogicalOf(2160), Is.EqualTo(1080));
        Assert.That(UiScale.OfRatio(5, 4).LogicalOf(1080), Is.EqualTo(864));

        // 1081 pixels is 864 4/5 units: the layout gets 864, so what it lays out never reaches past the target.
        Assert.That(UiScale.OfRatio(5, 4).LogicalOf(1081), Is.EqualTo(864));
    }

    [Test]
    public void LogicalOf_ATargetTooSmallForOneUnit_ThrowsNamingTheTarget()
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => UiScale.OfRatio(4, 1).LogicalOf(3));

        Assert.That(thrown!.Message, Does.Contain("3"));
    }

    [Test]
    public void PixelsOf_AScaleNoFactoryBuilt_ThrowsSayingSo()
    {
        // A struct cannot keep a caller from writing default(UiScale), whose ratio is 0/0.
        var thrown = Assert.Throws<InvalidOperationException>(() => default(UiScale).PixelsOf(10));

        Assert.That(thrown!.Message, Does.Contain(nameof(UiScale.OfRatio)));
    }

    // A window of 800 units drawn in 1600 pixels is what a display scaled to 200 per cent gives, and one of
    // 800 in 800 pixels is a display that scales nothing.
    [TestCase(0f, 800, 1600, 0)]
    [TestCase(10.75f, 800, 1600, 21)]
    [TestCase(799.5f, 800, 1600, 1599)]
    [TestCase(10.75f, 800, 800, 10)]
    public void PixelInTheWindow_AMousePositionInWindowUnits_IsThePixelItFallsOn(
        float position, int windowSize, int windowSizeInPixels, int expected) =>
        Assert.That(UiScale.PixelInTheWindow(position, windowSize, windowSizeInPixels), Is.EqualTo(expected));

    [Test]
    public void PixelInTheWindow_AMousePositionLeftOfTheWindow_IsLeftOfItsFirstPixel() =>
        Assert.That(UiScale.PixelInTheWindow(-0.25f, 800, 1600), Is.EqualTo(-1));

    [Test]
    public void PixelInTheWindow_AWindowOfNoSize_IsRefused() =>
        Assert.That(() => UiScale.PixelInTheWindow(1f, 0, 1600), Throws.InstanceOf<ArgumentOutOfRangeException>());

    [Test]
    public void One_TheScaleOfADisplayThatScalesNothing_LeavesEveryEdgeWhereItWas()
    {
        Assert.That(UiScale.One, Is.EqualTo(UiScale.OfRatio(1, 1)));
        Assert.That(UiScale.One.PixelsOf(new LaidOutRect(3, 4, 5, 6)), Is.EqualTo(new LaidOutRect(3, 4, 5, 6)));
    }
}
