// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The measure every accuracy test reports in: how far a result is from the reference, counted in the last
/// places of the type the result is held in.
/// </summary>
public class ErrorInUlpsTests
{
    [TestCase(1.0)]
    [TestCase(0.0)]
    [TestCase(1e-300)]
    [TestCase(-7.25)]
    [TestCase(1.7976931348623157e308)]
    public void ErrorInUlps_OfAResultThatIsTheReference_IsZero(double result)
    {
        Assert.That(AccuracyReference.ErrorInUlps(result, Real.FromDouble(result)).IsZero, Is.True);
    }

    [TestCase(1.0)]
    [TestCase(0.5)]
    [TestCase(1e-300)]
    [TestCase(8.98846567431158e307)]
    public void ErrorInUlps_OfTheStepAboveAValue_IsOneLastPlace(double power)
    {
        Assert.That(AccuracyReference.ErrorInUlps(double.BitIncrement(power), Real.FromDouble(power)),
            Is.EqualTo(Real.One));
    }

    [TestCase(1.0)]
    [TestCase(0.5)]
    [TestCase(2.0)]
    [TestCase(8.98846567431158e307)]
    public void ErrorInUlps_OfTheStepBelowAPowerOfTwo_IsHalfALastPlace(double power)
    {
        // Below a power of two the last places are half as wide, and the reference sits in that lower size.
        Assert.That(AccuracyReference.ErrorInUlps(double.BitDecrement(power), Real.FromDouble(power)),
            Is.EqualTo(-Real.One.ScaleByPowerOfTwo(-1)));
    }

    [Test]
    public void ErrorInUlps_OfAReferenceHalfwayBetweenTwoResults_IsHalfALastPlaceFromEach()
    {
        var halfway = Real.One + Real.One.ScaleByPowerOfTwo(-53);

        Assert.That(AccuracyReference.ErrorInUlps(1.0, halfway),
            Is.EqualTo(-Real.One.ScaleByPowerOfTwo(-1)));
        Assert.That(AccuracyReference.ErrorInUlps(double.BitIncrement(1.0), halfway),
            Is.EqualTo(Real.One.ScaleByPowerOfTwo(-1)));
    }

    [Test]
    public void ErrorInUlps_JustBelowAPowerOfTwo_CountsTheNarrowerLastPlacesOfThatSize()
    {
        // A quarter of the way down the last place below one: the reference lies in the size that ends at
        // one, where a last place is 2^-53, not the 2^-52 it would be just above.
        var belowOne = Real.One - Real.One.ScaleByPowerOfTwo(-54);

        Assert.That(AccuracyReference.ErrorInUlps(1.0, belowOne),
            Is.EqualTo(Real.One.ScaleByPowerOfTwo(-1)));
        Assert.That(AccuracyReference.ErrorInUlps(double.BitDecrement(1.0), belowOne),
            Is.EqualTo(-Real.One.ScaleByPowerOfTwo(-1)));
    }

    [Test]
    public void ErrorInUlps_AmongTheSmallestDoubles_CountsTheFixedStepTheyShare()
    {
        var four = Real.FromDouble(double.Epsilon).ScaleByPowerOfTwo(2);

        // The smallest size of all: the step below the smallest ordinary double is the step above it, not
        // half of it, because below that the steps stop halving.
        Assert.That(
            AccuracyReference.ErrorInUlps(
                double.BitDecrement(2.2250738585072014e-308), Real.FromDouble(2.2250738585072014e-308)),
            Is.EqualTo(-Real.One));

        Assert.That(AccuracyReference.ErrorInUlps(3.0 * double.Epsilon, four), Is.EqualTo(-Real.One));
        Assert.That(AccuracyReference.ErrorInUlps(5.0 * double.Epsilon, four), Is.EqualTo(Real.One));
    }

    [Test]
    public void ErrorInUlps_OfAResultBesideZero_CountsTheSmallestStepThereIs()
    {
        Assert.That(AccuracyReference.ErrorInUlps(double.Epsilon, Real.Zero), Is.EqualTo(Real.One));
        Assert.That(AccuracyReference.ErrorInUlps(0.0, Real.Zero).IsZero, Is.True);
        Assert.That(AccuracyReference.ErrorInUlps(-double.Epsilon, Real.Zero), Is.EqualTo(-Real.One));
    }

    [Test]
    public void ErrorInUlps_OfAResultFarFromTheReference_CountsEveryPlaceBetween()
    {
        Assert.That(AccuracyReference.ErrorInUlps(1.0 + (16.0 * 2.220446049250313e-16), Real.One),
            Is.EqualTo(Real.FromInteger(16)));
    }

    [TestCase(1.0f)]
    [TestCase(0.0f)]
    [TestCase(-7.25f)]
    [TestCase(3.4028235e38f)]
    public void ErrorInUlps_OfASingleThatIsTheReference_IsZero(float result)
    {
        Assert.That(AccuracyReference.ErrorInUlps(result, Real.FromSingle(result)).IsZero, Is.True);
    }

    [Test]
    public void ErrorInUlps_OfASingle_CountsTheLastPlacesOfASingleNotOfADouble()
    {
        Assert.That(AccuracyReference.ErrorInUlps(float.BitIncrement(1.0f), Real.One),
            Is.EqualTo(Real.One));
        Assert.That(AccuracyReference.ErrorInUlps(float.BitDecrement(1.0f), Real.One),
            Is.EqualTo(-Real.One.ScaleByPowerOfTwo(-1)));
        Assert.That(AccuracyReference.ErrorInUlps(1.0f, Real.One + Real.One.ScaleByPowerOfTwo(-24)),
            Is.EqualTo(-Real.One.ScaleByPowerOfTwo(-1)));
    }

    [Test]
    public void ErrorInUlps_AmongTheSmallestSingles_CountsTheFixedStepTheyShare()
    {
        Assert.That(AccuracyReference.ErrorInUlps(float.Epsilon, Real.Zero), Is.EqualTo(Real.One));
        Assert.That(
            AccuracyReference.ErrorInUlps(3.0f * float.Epsilon, Real.FromSingle(float.Epsilon)
                .ScaleByPowerOfTwo(2)),
            Is.EqualTo(-Real.One));
    }
}
