// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// A <see cref="Fixed64"/> raised to the power of another: an answer for every base at or above zero whose
/// result the range holds, and a refusal for a negative base and for zero to a negative power. The error
/// over the whole range is measured in the accuracy fixture; these are the cases a reader can check by hand.
/// </summary>
public class DMathPowTests
{
    // 2^32 steps to the whole number, so a raw value of this is one.
    private const long RawOne = 1L << 32;

    // The expected raws are the base to the power of the exponent, times 2³², rounded half to even over
    // exact decimals in Python - the same quantity the reference computes and a different implementation of
    // it. A reader can check the whole ones against the powers they name.
    [TestCase(2L * RawOne, 2L * RawOne, 17_179_869_184L, TestName = "two squared is four")]
    [TestCase(2L * RawOne, 3L * RawOne, 34_359_738_368L, TestName = "two cubed is eight")]
    [TestCase(2L * RawOne, 10L * RawOne, 4_398_046_511_104L, TestName = "two to the tenth is 1,024")]
    [TestCase(10L * RawOne, 3L * RawOne, 4_294_967_296_000L, TestName = "ten cubed is 1,000")]
    [TestCase(RawOne / 2, 2L * RawOne, 1_073_741_824L, TestName = "a half squared is a quarter")]
    [TestCase(10L * RawOne, RawOne / 2, 13_581_879_131L, TestName = "the root of ten")]
    [TestCase(2L * RawOne, RawOne / 2, 6_074_001_000L, TestName = "the root of two")]
    [TestCase(RawOne / 4, -RawOne / 2, 8_589_934_592L, TestName = "a quarter to the minus half is two")]
    [TestCase(3L * RawOne, -RawOne, 1_431_655_765L, TestName = "three to the minus first is a third")]
    [TestCase(4_509_715_660L, 20L * RawOne, 11_395_826_830L, TestName = "a rate of 1.05 over 20 periods")]
    [TestCase(4_252_017_623L, 100L * RawOne, 1_572_096_934L, TestName = "a decay of 0.99 over 100 periods")]
    public void Pow_OfAPairAReaderCanCheck_IsTheNearestStep(long value, long exponent, long expected) =>
        Assert.That(
            DMath.Pow(Fixed64.FromRaw(value), Fixed64.FromRaw(exponent)),
            Is.EqualTo(Fixed64.FromRaw(expected)));

    /// <summary>
    /// The exponent is a <see cref="Fixed64"/>, not a whole number, so a third of one is the nearest value
    /// to a third and not a third: eight to that power is a step below two, which is the right answer to the
    /// question asked and worth seeing written down.
    /// </summary>
    [Test]
    public void Pow_OfEightToTheNearestValueToAThird_IsAStepBelowTwo() =>
        Assert.That(
            DMath.Pow(Fixed64.FromRaw(8L * RawOne), Fixed64.FromRaw(RawOne / 3)),
            Is.EqualTo(Fixed64.FromRaw((2L * RawOne) - 1)));

    // Nothing to approximate: the exponent is zero, so the answer is one whatever the base, and zero to the
    // zeroth is one by the same convention every other power function keeps.
    [TestCase(0L)]
    [TestCase(1L)]
    [TestCase(RawOne)]
    [TestCase(2L * RawOne)]
    [TestCase(long.MaxValue)]
    public void Pow_OfAnyBaseToTheZerothPower_IsExactlyOne(long value) =>
        Assert.That(DMath.Pow(Fixed64.FromRaw(value), Fixed64.Zero), Is.EqualTo(Fixed64.One));

    [TestCase(0L)]
    [TestCase(1L)]
    [TestCase(-1L)]
    [TestCase(long.MaxValue)]
    [TestCase(long.MinValue)]
    public void Pow_OfOneToAnyPower_IsExactlyOne(long exponent) =>
        Assert.That(DMath.Pow(Fixed64.One, Fixed64.FromRaw(exponent)), Is.EqualTo(Fixed64.One));

    /// <summary>
    /// A power of one leaves the base alone, exactly, over the whole range: the logarithm the function takes
    /// and the exponential it takes back are each approximations, and this is the round trip through both
    /// that a caller is most likely to notice.
    /// </summary>
    [TestCase(1L)]
    [TestCase(2L)]
    [TestCase(RawOne - 1)]
    [TestCase(RawOne + 1)]
    [TestCase(1L << 31)]
    [TestCase(1L << 62)]
    [TestCase(123_456_789_012_345L)]
    [TestCase(long.MaxValue - 1)]
    [TestCase(long.MaxValue)]
    public void Pow_OfAnyBaseToTheFirstPower_IsTheBase(long value) =>
        Assert.That(DMath.Pow(Fixed64.FromRaw(value), Fixed64.One), Is.EqualTo(Fixed64.FromRaw(value)));

    /// <summary>
    /// A half power is a square root, and <see cref="DMath.Sqrt"/> is correctly rounded, so on a perfect
    /// square the two functions have to agree to the step. They share no code and no table: Sqrt is exact
    /// integer arithmetic and this is a logarithm and an exponential.
    /// </summary>
    [TestCase(4L)]
    [TestCase(9L)]
    [TestCase(100L)]
    [TestCase(65_536L)]
    [TestCase(1L << 30)]
    public void Pow_OfAPerfectSquareToTheHalfPower_IsItsSquareRoot(long square)
    {
        var value = Fixed64.FromRaw(square * RawOne);

        Assert.That(
            DMath.Pow(value, Fixed64.FromRaw(RawOne / 2)), Is.EqualTo(DMath.Sqrt(value)));
    }

    /// <summary>
    /// Zero to a positive power is zero; to a negative one it is a pole, which no value stands for, so the
    /// function refuses rather than answering.
    /// </summary>
    [TestCase(1L)]
    [TestCase(RawOne)]
    [TestCase(long.MaxValue)]
    public void Pow_OfZeroToAPositivePower_IsZero(long exponent) =>
        Assert.That(DMath.Pow(Fixed64.Zero, Fixed64.FromRaw(exponent)), Is.EqualTo(Fixed64.Zero));

    [TestCase(-1L)]
    [TestCase(-RawOne)]
    [TestCase(long.MinValue)]
    public void Pow_OfZeroToANegativePower_ThrowsNamingTheFunction(long exponent)
    {
        var thrown = Assert.Throws<DivideByZeroException>(
            () => DMath.Pow(Fixed64.Zero, Fixed64.FromRaw(exponent)));

        Assert.That(thrown!.Message, Does.Contain("DMath Pow"));
    }

    // A negative base has no real power at a fractional exponent, and the exponent here is a Fixed64 and so
    // fractional in general: the function takes bases at or above zero and refuses the rest, as Log does.
    [TestCase(-1L, 2L * RawOne)]
    [TestCase(-RawOne, 2L * RawOne)]
    [TestCase(-RawOne, RawOne / 2)]
    [TestCase(long.MinValue, RawOne)]
    [TestCase(-RawOne, 0L)]
    public void Pow_OfANegativeBase_ThrowsNamingTheFunction(long value, long exponent)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(
            () => DMath.Pow(Fixed64.FromRaw(value), Fixed64.FromRaw(exponent)));

        Assert.That(thrown!.Message, Does.Contain("DMath Pow"));
    }

    /// <summary>
    /// The top of the range, reached one step of the exponent at a time. Two to the thirty-first is the
    /// first whole power past what a <see cref="Fixed64"/> holds, and the step of the exponent below it
    /// lands four hundred million steps under the top.
    /// </summary>
    [TestCase(2L * RawOne, (31L * RawOne) - 1, 9_223_372_035_366_253_572L)]
    [TestCase(2L * RawOne, 30L * RawOne, 4_611_686_018_427_387_904L)]
    [TestCase(long.MaxValue, RawOne - 1, 9_223_371_990_710_586_609L)]
    public void Pow_JustInsideTheTopOfTheRange_IsTheNearestStep(long value, long exponent, long expected) =>
        Assert.That(
            DMath.Pow(Fixed64.FromRaw(value), Fixed64.FromRaw(exponent)),
            Is.EqualTo(Fixed64.FromRaw(expected)));

    [TestCase(2L * RawOne, 31L * RawOne)]
    [TestCase(2L * RawOne, 64L * RawOne)]
    [TestCase(long.MaxValue, RawOne + 1)]
    [TestCase(long.MaxValue, long.MaxValue)]
    [TestCase(1L, long.MinValue)]
    [TestCase(RawOne / 2, long.MinValue)]
    public void Pow_WhoseResultDoesNotFit_ThrowsNamingTheFunction(long value, long exponent)
    {
        var thrown = Assert.Throws<OverflowException>(
            () => DMath.Pow(Fixed64.FromRaw(value), Fixed64.FromRaw(exponent)));

        Assert.That(thrown!.Message, Does.Contain("DMath Pow"));
    }

    /// <summary>
    /// The small end answers rather than refusing, as <see cref="DMath.Exp"/>'s does: zero is the value the
    /// range holds nearest a result under half a step. Two to the minus thirty-third is exactly half a step,
    /// so the tie goes to the even neighbour, which is zero.
    /// </summary>
    [TestCase(2L * RawOne, -32L * RawOne, 1L)]
    [TestCase(2L * RawOne, (-33L * RawOne) + 1, 1L)]
    [TestCase(2L * RawOne, -33L * RawOne, 0L)]
    [TestCase(2L * RawOne, -64L * RawOne, 0L)]
    [TestCase(1L, 2L * RawOne, 0L)]
    [TestCase(RawOne / 2, long.MaxValue, 0L)]
    public void Pow_WhoseResultIsAtOrUnderHalfAStep_IsZeroOrTheStep(
        long value, long exponent, long expected) =>
        Assert.That(
            DMath.Pow(Fixed64.FromRaw(value), Fixed64.FromRaw(exponent)),
            Is.EqualTo(Fixed64.FromRaw(expected)));

    /// <summary>
    /// Where the function's two halves meet its neighbours: the largest value's logarithm is the largest
    /// argument <see cref="DMath.Exp"/> answers (<c>DMathLogTests</c> holds that), so the largest value to
    /// the first power is the top of the range and a single step more of the exponent is past it. The three
    /// functions were written from different series and none reads another's constants, so this holds the
    /// place all three put the end of the range at.
    /// </summary>
    [Test]
    public void Pow_OfTheLargestValueToTheFirstPower_IsTheTopOfTheRangeAndAStepMoreIsPastIt()
    {
        Assert.Multiple(() =>
        {
            Assert.That(DMath.Pow(Fixed64.MaxValue, Fixed64.One), Is.EqualTo(Fixed64.MaxValue));
            Assert.That(
                () => DMath.Pow(Fixed64.MaxValue, Fixed64.One + Fixed64.Epsilon),
                Throws.TypeOf<OverflowException>());
            Assert.That(DMath.Log(Fixed64.MaxValue), Is.EqualTo(Fixed64.FromRaw(92_288_378_626L)));
        });
    }

    /// <summary>
    /// A base a single step either side of one, to the largest power there is. This is where the exponent
    /// multiplies the logarithm's own error up hardest - the logarithm is 2⁻³², the exponent 2³¹ - and so
    /// where the stated bound is widest; the answers are still the nearest step.
    /// </summary>
    [TestCase(RawOne + 1, long.MaxValue, 7_081_203_937L)]
    [TestCase(RawOne - 1, long.MaxValue, 2_605_029_347L)]
    [TestCase(RawOne + 1, -long.MaxValue, 2_605_029_348L)]
    public void Pow_OfABaseAStepFromOneToTheLargestPower_IsTheNearestStep(
        long value, long exponent, long expected) =>
        Assert.That(
            DMath.Pow(Fixed64.FromRaw(value), Fixed64.FromRaw(exponent)),
            Is.EqualTo(Fixed64.FromRaw(expected)));
}
