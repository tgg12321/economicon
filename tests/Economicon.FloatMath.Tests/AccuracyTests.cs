// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// What the library answers, measured against the reference over the whole range each function takes. One
/// last place is the bar: the result is either the nearest double to the true value or its neighbour, so no
/// caller can see a step that is not there.
/// </summary>
public class AccuracyTests
{
    /// <summary>
    /// Enough arguments for a sweep to meet every shape many times while staying inside the fast tier's
    /// second. The slow sweep is the one that covers the range.
    /// </summary>
    private const int Sample = 1_000;

    private const int Sweep = 100_000;

    /// <summary>Where a power's true value stands above every finite double, and below every one but zero.</summary>
    private const int OverflowLeadingBit = 1024;

    private const int SmallestDoubleLeadingBit = -1075;

    /// <summary>An error no measurement gives, for an answer at the wrong end of the range altogether.</summary>
    private const double PastCounting = double.PositiveInfinity;

    // At the midpoint above MaxValue, ties round to the next binade and overflow.
    private static readonly Real OverflowThreshold =
        Real.One.ScaleByPowerOfTwo(1024) - Real.One.ScaleByPowerOfTwo(970);

    [TestCase(1)]
    [TestCase(-1)]
    public void ErrorOfAPower_OfInfinity_IsAcceptedOnlyAtTheOverflowThreshold(int sign)
    {
        var infinity = sign > 0 ? double.PositiveInfinity : double.NegativeInfinity;
        var direction = Real.FromInteger(sign);
        var below = OverflowThreshold - Real.One.ScaleByPowerOfTwo(969);
        var above = OverflowThreshold + Real.One.ScaleByPowerOfTwo(969);

        Assert.That(ErrorOfAPower(infinity, below * direction), Is.EqualTo(PastCounting));
        Assert.That(ErrorOfAPower(infinity, OverflowThreshold * direction), Is.Zero);
        Assert.That(ErrorOfAPower(infinity, above * direction), Is.Zero);
        Assert.That(ErrorOfAPower(-infinity, OverflowThreshold * direction), Is.EqualTo(PastCounting));
    }

    [Test]
    public void ErrorOfAPower_OfInfinityBelowTheOverflowThreshold_RejectsTheFifthPower()
    {
        var x = Real.FromDouble(BitConverter.Int64BitsToDouble(0x4CBBDB8CDADBE120));
        // Five 53-bit factors fit exactly in Real, independently of the transcendental reference.
        var reference = x * x * x * x * x;

        Assert.That(reference > Real.FromDouble(double.MaxValue), Is.True);
        Assert.That(reference < OverflowThreshold, Is.True);
        Assert.That(reference.ToDouble(), Is.EqualTo(double.MaxValue));
        Assert.That(ErrorOfAPower(double.PositiveInfinity, reference), Is.EqualTo(PastCounting));
    }

    [Test]
    public void Exp_OverASampleOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Exp", Sample, Arguments.ForExponential, FMath.Exp, AccuracyReference.Exp);

    [Test]
    public void Log_OverASampleOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Log", Sample, Arguments.ForLogarithm, FMath.Log, AccuracyReference.Log);

    [Test]
    public void Log10_OverASampleOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Log10", Sample, Arguments.ForLogarithm, FMath.Log10, AccuracyReference.Log10);

    [Test]
    public void Pow_OverASampleOfPairs_IsWithinOneLastPlace() => AssertPowersAreWithinOneLastPlace(Sample);

    [Test]
    public void Sin_OverASampleOfAngles_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Sin", Sample, Arguments.ForAngle, FMath.Sin, AccuracyReference.Sin);

    [Test]
    public void Cos_OverASampleOfAngles_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Cos", Sample, Arguments.ForAngle, FMath.Cos, AccuracyReference.Cos);

    [Test]
    public void Tan_OverASampleOfAngles_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Tan", Sample, Arguments.ForAngle, FMath.Tan, AccuracyReference.Tan);

    [Test]
    public void Asin_OverASampleOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Asin", Sample, Arguments.ForUnitRange, FMath.Asin, AccuracyReference.Asin);

    [Test]
    public void Acos_OverASampleOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Acos", Sample, Arguments.ForUnitRange, FMath.Acos, AccuracyReference.Acos);

    [Test]
    public void Atan2_OverASampleOfDirections_IsWithinOneLastPlace() =>
        AssertDirectionsAreWithinOneLastPlace(Sample);

    [Test]
    public void SinCos_OverASampleOfAngles_ReturnsTheSameBitsAsTheSingleCalls() =>
        AssertSinCosAgrees(Sample);

    [Test]
    [Category("Slow")]
    public void Exp_OverTheWholeRangeOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Exp", Sweep, Arguments.ForExponential, FMath.Exp, AccuracyReference.Exp);

    [Test]
    [Category("Slow")]
    public void Log_OverTheWholeRangeOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Log", Sweep, Arguments.ForLogarithm, FMath.Log, AccuracyReference.Log);

    [Test]
    [Category("Slow")]
    public void Log10_OverTheWholeRangeOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Log10", Sweep, Arguments.ForLogarithm, FMath.Log10, AccuracyReference.Log10);

    [Test]
    [Category("Slow")]
    public void Pow_OverTheWholeRangeOfPairs_IsWithinOneLastPlace() => AssertPowersAreWithinOneLastPlace(Sweep);

    [Test]
    [Category("Slow")]
    public void Sin_OverTheWholeRangeOfAngles_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Sin", Sweep, Arguments.ForAngle, FMath.Sin, AccuracyReference.Sin);

    [Test]
    [Category("Slow")]
    public void Cos_OverTheWholeRangeOfAngles_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Cos", Sweep, Arguments.ForAngle, FMath.Cos, AccuracyReference.Cos);

    [Test]
    [Category("Slow")]
    public void Tan_OverTheWholeRangeOfAngles_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Tan", Sweep, Arguments.ForAngle, FMath.Tan, AccuracyReference.Tan);

    [Test]
    [Category("Slow")]
    public void SinCos_OverTheWholeRangeOfAngles_ReturnsTheSameBitsAsTheSingleCalls() =>
        AssertSinCosAgrees(Sweep);

    [Test]
    [Category("Slow")]
    public void Asin_OverTheWholeRangeOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Asin", Sweep, Arguments.ForUnitRange, FMath.Asin, AccuracyReference.Asin);

    [Test]
    [Category("Slow")]
    public void Acos_OverTheWholeRangeOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Acos", Sweep, Arguments.ForUnitRange, FMath.Acos, AccuracyReference.Acos);

    [Test]
    [Category("Slow")]
    public void Atan2_OverTheWholeRangeOfDirections_IsWithinOneLastPlace() =>
        AssertDirectionsAreWithinOneLastPlace(Sweep);

    /// <summary>
    /// Checks the pair against the single calls over <paramref name="count"/> angles, bit for bit. The two
    /// share one reduction, so a pair that drifted from the single calls would be a second answer for the
    /// same angle: callers that mix them would see the sine jump between two values.
    /// </summary>
    private static void AssertSinCosAgrees(int count)
    {
        var disagreements = 0;
        var firstDisagreement = 0.0;
        for (var counter = 0L; counter < count; counter++)
        {
            var angle = Arguments.ForAngle(counter);
            var (sine, cosine) = FMath.SinCos(angle);
            if (BitConverter.DoubleToInt64Bits(sine) == BitConverter.DoubleToInt64Bits(FMath.Sin(angle))
                && BitConverter.DoubleToInt64Bits(cosine) == BitConverter.DoubleToInt64Bits(FMath.Cos(angle)))
            {
                continue;
            }

            disagreements++;
            if (disagreements == 1)
            {
                firstDisagreement = angle;
            }
        }

        Assert.That(
            disagreements,
            Is.Zero,
            string.Create(
                CultureInfo.InvariantCulture,
                $"SinCos differs from the single calls at {disagreements} of {count} angles, first at {firstDisagreement:R}"));
    }

    /// <summary>
    /// Puts <paramref name="count"/> arguments through <paramref name="computed"/> and
    /// <paramref name="reference"/> and reports the widest gap and the argument that caused it, so a change
    /// that erodes the accuracy without crossing the bar still shows in the run's output.
    /// </summary>
    private static void AssertWithinOneLastPlace(
        string name,
        int count,
        Func<long, double> argumentAt,
        Func<double, double> computed,
        Func<double, Real> reference)
    {
        var worst = 0.0;
        var worstArgument = 0.0;
        for (var counter = 0L; counter < count; counter++)
        {
            var argument = argumentAt(counter);
            var error = AccuracyReference.ErrorInUlps(computed(argument), reference(argument)).Abs().ToDouble();
            if (error > worst)
            {
                worst = error;
                worstArgument = argument;
            }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{name}: worst error {worst:G4} last places over {count} arguments, at {worstArgument:R}"));
        Assert.That(worst, Is.LessThanOrEqualTo(1.0));
    }

    /// <summary>
    /// The same measurement for the arc tangent of two legs, whose answer is pinned down by the pair rather
    /// than by either leg, so the pair that caused the widest gap is what gets printed.
    /// </summary>
    private static void AssertDirectionsAreWithinOneLastPlace(int count)
    {
        var worst = 0.0;
        var worstHeight = 0.0;
        var worstBreadth = 0.0;
        for (var counter = 0L; counter < count; counter++)
        {
            var (y, x) = Arguments.ForDirection(counter);
            var error = AccuracyReference.ErrorInUlps(FMath.Atan2(y, x), AccuracyReference.Atan2(y, x))
                .Abs()
                .ToDouble();
            if (error > worst)
            {
                worst = error;
                worstHeight = y;
                worstBreadth = x;
            }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Atan2: worst error {worst:G4} last places over {count} directions, at {worstHeight:R} over {worstBreadth:R}"));
        Assert.That(worst, Is.LessThanOrEqualTo(1.0));
    }

    /// <summary>
    /// The same measurement for the power, which takes two arguments and whose true value reaches past both
    /// ends of what a double holds: there the result can only be the infinity or the zero the standard asks
    /// for, and a last place has no width to count in.
    /// </summary>
    private static void AssertPowersAreWithinOneLastPlace(int count)
    {
        var worst = 0.0;
        var worstBase = 0.0;
        var worstExponent = 0.0;
        for (var counter = 0L; counter < count; counter++)
        {
            var (theBase, exponent) = Arguments.ForPower(counter);
            var error = ErrorOfAPower(FMath.Pow(theBase, exponent), AccuracyReference.Pow(theBase, exponent));
            if (error > worst)
            {
                worst = error;
                worstBase = theBase;
                worstExponent = exponent;
            }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Pow: worst error {worst:G4} last places over {count} pairs, at {worstBase:R} to {worstExponent:R}"));
        Assert.That(worst, Is.LessThanOrEqualTo(1.0));
    }

    /// <summary>
    /// How far <paramref name="result"/> is from <paramref name="reference"/> in last places, counting an
    /// answer at the wrong end of the range as past counting so the pair that caused it is the one printed.
    /// </summary>
    private static double ErrorOfAPower(double result, Real reference)
    {
        var negative = reference.Sign < 0;
        var leadingBit = reference.Exponent + Real.Bits - 1;
        if (leadingBit >= OverflowLeadingBit)
        {
            // Two to the 1024 and above is past every finite double, however it rounds.
            return double.IsInfinity(result) && double.IsNegative(result) == negative ? 0.0 : PastCounting;
        }

        if (leadingBit < SmallestDoubleLeadingBit)
        {
            // Under half the smallest double above zero, so nothing but a zero of the same sign will do.
            return result == 0.0 && double.IsNegative(result) == negative ? 0.0 : PastCounting;
        }

        if (!double.IsFinite(result))
        {
            // Infinity is nearest only from the midpoint above MaxValue onwards.
            return double.IsInfinity(result) && reference.Abs() >= OverflowThreshold
                && double.IsNegative(result) == negative ? 0.0 : PastCounting;
        }

        return AccuracyReference.ErrorInUlps(result, reference).Abs().ToDouble();
    }
}
