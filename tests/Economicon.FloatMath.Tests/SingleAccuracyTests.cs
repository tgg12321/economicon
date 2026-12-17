// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// What the library's <c>float</c> functions answer, measured against the same reference over the whole
/// range each one takes. One last place of a <c>float</c> is the bar: each function works in double and
/// rounds once, so the double's own last place adds a thousand-millionth of a float's to the half a float's
/// the rounding costs, and the total stays inside the one last place the library promises.
/// </summary>
public class SingleAccuracyTests
{
    /// <summary>
    /// Enough arguments for a sweep to meet every shape many times while staying inside the fast tier's
    /// second. The slow sweep is the one that covers the range.
    /// </summary>
    private const int Sample = 1_000;

    private const int Sweep = 100_000;

    /// <summary>Where a power's true value stands above every finite float, and below every one but zero.</summary>
    private const int OverflowLeadingBit = 128;

    private const int SmallestSingleLeadingBit = -150;

    /// <summary>An error no measurement gives, for an answer at the wrong end of the range altogether.</summary>
    private const double PastCounting = double.PositiveInfinity;

    // At the midpoint above MaxValue, ties round to the next binade and overflow.
    private static readonly Real OverflowThreshold =
        Real.One.ScaleByPowerOfTwo(128) - Real.One.ScaleByPowerOfTwo(103);

    [TestCase(1)]
    [TestCase(-1)]
    public void ErrorOfAPower_OfInfinity_IsAcceptedOnlyAtTheOverflowThreshold(int sign)
    {
        var infinity = sign > 0 ? float.PositiveInfinity : float.NegativeInfinity;
        var direction = Real.FromInteger(sign);
        var below = OverflowThreshold - Real.One.ScaleByPowerOfTwo(102);
        var above = OverflowThreshold + Real.One.ScaleByPowerOfTwo(102);

        Assert.That(ErrorOfAPower(infinity, below * direction), Is.EqualTo(PastCounting));
        Assert.That(ErrorOfAPower(infinity, OverflowThreshold * direction), Is.Zero);
        Assert.That(ErrorOfAPower(infinity, above * direction), Is.Zero);
        Assert.That(ErrorOfAPower(-infinity, OverflowThreshold * direction), Is.EqualTo(PastCounting));
    }

    [Test]
    public void Exp_OverASampleOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Exp", Sample, SingleArguments.ForExponential, FMath.Exp, AccuracyReference.Exp);

    [Test]
    public void Log_OverASampleOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Log", Sample, SingleArguments.ForLogarithm, FMath.Log, AccuracyReference.Log);

    [Test]
    public void Log10_OverASampleOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace(
            "Log10", Sample, SingleArguments.ForLogarithm, FMath.Log10, AccuracyReference.Log10);

    [Test]
    public void Pow_OverASampleOfPairs_IsWithinOneLastPlace() => AssertPowersAreWithinOneLastPlace(Sample);

    [Test]
    public void Sin_OverASampleOfAngles_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Sin", Sample, SingleArguments.ForAngle, FMath.Sin, AccuracyReference.Sin);

    [Test]
    public void Cos_OverASampleOfAngles_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Cos", Sample, SingleArguments.ForAngle, FMath.Cos, AccuracyReference.Cos);

    [Test]
    public void Acos_OverASampleOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Acos", Sample, SingleArguments.ForUnitRange, FMath.Acos, AccuracyReference.Acos);

    [Test]
    [Category("Slow")]
    public void Exp_OverTheWholeRangeOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Exp", Sweep, SingleArguments.ForExponential, FMath.Exp, AccuracyReference.Exp);

    [Test]
    [Category("Slow")]
    public void Log_OverTheWholeRangeOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Log", Sweep, SingleArguments.ForLogarithm, FMath.Log, AccuracyReference.Log);

    [Test]
    [Category("Slow")]
    public void Log10_OverTheWholeRangeOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Log10", Sweep, SingleArguments.ForLogarithm, FMath.Log10, AccuracyReference.Log10);

    [Test]
    [Category("Slow")]
    public void Pow_OverTheWholeRangeOfPairs_IsWithinOneLastPlace() => AssertPowersAreWithinOneLastPlace(Sweep);

    [Test]
    [Category("Slow")]
    public void Sin_OverTheWholeRangeOfAngles_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Sin", Sweep, SingleArguments.ForAngle, FMath.Sin, AccuracyReference.Sin);

    [Test]
    [Category("Slow")]
    public void Cos_OverTheWholeRangeOfAngles_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Cos", Sweep, SingleArguments.ForAngle, FMath.Cos, AccuracyReference.Cos);

    [Test]
    [Category("Slow")]
    public void Acos_OverTheWholeRangeOfArguments_IsWithinOneLastPlace() =>
        AssertWithinOneLastPlace("Acos", Sweep, SingleArguments.ForUnitRange, FMath.Acos, AccuracyReference.Acos);

    /// <summary>
    /// Puts <paramref name="count"/> arguments through <paramref name="computed"/> and
    /// <paramref name="reference"/> and reports the widest gap and the argument that caused it, so a change
    /// that erodes the accuracy without crossing the bar still shows in the run's output. The reference
    /// takes the argument widened, which is exact, so it answers for the float the library was given.
    /// </summary>
    private static void AssertWithinOneLastPlace(
        string name,
        int count,
        Func<long, float> argumentAt,
        Func<float, float> computed,
        Func<double, Real> reference)
    {
        var worst = 0.0;
        var worstArgument = 0.0f;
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
            $"Single {name}: worst error {worst:G4} last places over {count} arguments, at {worstArgument:R}"));
        Assert.That(worst, Is.LessThanOrEqualTo(1.0));
    }

    /// <summary>
    /// The same measurement for the power, which takes two arguments and whose true value reaches past both
    /// ends of what a float holds: there the result can only be the infinity or the zero the standard asks
    /// for, and a last place has no width to count in.
    /// </summary>
    private static void AssertPowersAreWithinOneLastPlace(int count)
    {
        var worst = 0.0;
        var worstBase = 0.0f;
        var worstExponent = 0.0f;
        for (var counter = 0L; counter < count; counter++)
        {
            var (theBase, exponent) = SingleArguments.ForPower(counter);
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
            $"Single Pow: worst error {worst:G4} last places over {count} pairs, at {worstBase:R} to {worstExponent:R}"));
        Assert.That(worst, Is.LessThanOrEqualTo(1.0));
    }

    /// <summary>
    /// How far a power is from its true value in last places, counting a result past an end of the range as
    /// right when it is the infinity or the zero of the correct sign, and as past counting when it is not.
    /// </summary>
    private static double ErrorOfAPower(float result, Real reference)
    {
        var negative = reference.Sign < 0;
        var leadingBit = reference.Exponent + Real.Bits - 1;
        if (leadingBit >= OverflowLeadingBit)
        {
            // Two to the 128 and above is past every finite float, however it rounds.
            return float.IsInfinity(result) && float.IsNegative(result) == negative ? 0.0 : PastCounting;
        }

        if (leadingBit < SmallestSingleLeadingBit)
        {
            // Under half the smallest float above zero, every rounding gives a zero of the true value's sign.
            return result == 0.0f && float.IsNegative(result) == negative ? 0.0 : PastCounting;
        }

        if (!float.IsFinite(result))
        {
            // Infinity is nearest only from the midpoint above MaxValue onwards.
            return float.IsInfinity(result) && reference.Abs() >= OverflowThreshold
                && float.IsNegative(result) == negative
                ? 0.0
                : PastCounting;
        }

        return AccuracyReference.ErrorInUlps(result, reference).Abs().ToDouble();
    }
}
