// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// e to the power of a <see cref="Fixed64"/>: the nearest step, or one off it, over the whole range it takes.
/// The error over that range is measured in the accuracy fixture; these are the cases a reader can check by
/// hand, and the two ends where the function stops giving an answer.
/// </summary>
public class DMathExpTests
{
    // 2^32 steps to the whole number, so a raw value of this is one.
    private const long RawOne = 1L << 32;

    // The two ends of what Exp answers, as raw values: 21.487562597... and -22.873856958.... Above the first
    // the result is past the range a Fixed64 holds; below the second it rounds to zero. Both are restated
    // here as literals rather than read from the function, so a test fails if either end moves.
    private const long LargestArgument = 92_288_378_626L;

    private const long SmallestArgument = -98_242_467_570L;

    // The 45 arguments where the function's table is all there is to the answer - the whole numbers of 64ths
    // below the logarithm of two, for which nothing is left over for the series to approximate.
    private const int TableArgumentCount = 45;

    private const long ASixtyFourth = 1L << 26;

    [Test]
    public void Exp_OfZero_IsExactlyOne() => Assert.That(DMath.Exp(Fixed64.Zero), Is.EqualTo(Fixed64.One));

    // The expected raws are e to the power of each, times 2³², rounded half to even over exact integers in
    // Python - the same quantity the reference computes and a different implementation of it. The whole
    // numbers towards both ends are here because the result's size, not the argument's, is what the rounding
    // has to carry: at 20 the answer is two million billion steps, and at -22 it is one step.
    [TestCase(1L, 11_674_931_555L)]
    [TestCase(-1L, 1_580_030_169L)]
    [TestCase(2L, 31_735_754_293L)]
    [TestCase(-2L, 581_260_615L)]
    [TestCase(10L, 94_602_950_235_157L)]
    [TestCase(-10L, 194_991L)]
    [TestCase(15L, 14_040_322_704_823_566L)]
    [TestCase(18L, 282_007_420_101_203_878L)]
    [TestCase(20L, 2_083_768_647_442_498_562L)]
    [TestCase(-22L, 1L)]
    public void Exp_OfAWholeNumber_IsTheNearestStep(long whole, long expected) =>
        Assert.That(DMath.Exp(Fixed64.FromRaw(whole * RawOne)), Is.EqualTo(Fixed64.FromRaw(expected)));

    /// <summary>
    /// The stated bound in action, written out so a reader can see what one unit of the last place means
    /// here rather than taking it from the measurement. At 21 the true result's nearest step is
    /// 5,664,270,449,055,626,585 and the function gives the step above it: the mantissa it works in carries
    /// 63 fraction bits, and at this size one step of the answer is the last of those, so a result this
    /// large cannot be promised the nearest step. The answer is still exact to 18 decimal digits of 19.
    /// </summary>
    [Test]
    public void Exp_OfAWholeNumberWhoseResultFillsTheRange_IsWithinOneStepOfTheNearest() =>
        Assert.That(
            DMath.Exp(Fixed64.FromRaw(21 * RawOne)),
            Is.EqualTo(Fixed64.FromRaw(5_664_270_449_055_626_586L)));

    // The logarithm of two rounded to a step is 2,977,044,472 steps, and e to that power is two to within
    // less than half a step, so this one lands exactly on the whole number. It is the argument that drives
    // the reduction hardest: the part left over after taking out whole logarithms of two is as near to a
    // whole one as any argument gets, which is where a mantissa that cannot hold a value just under two
    // would wrap.
    [Test]
    public void Exp_OfTheRoundedLogarithmOfTwo_IsExactlyTwo() =>
        Assert.That(DMath.Exp(Fixed64.FromRaw(2_977_044_472L)), Is.EqualTo(Fixed64.FromRaw(2 * RawOne)));

    // The top of the range, where one step of the argument moves the answer by two billion steps.
    [Test]
    public void Exp_OfTheLargestArgumentItTakes_IsTheLargestResult() =>
        Assert.That(
            DMath.Exp(Fixed64.FromRaw(LargestArgument)),
            Is.EqualTo(Fixed64.FromRaw(9_223_372_035_981_320_729L)));

    [TestCase(LargestArgument + 1)]
    [TestCase(long.MaxValue)]
    public void Exp_OfAnArgumentWhoseResultDoesNotFit_ThrowsNamingTheFunction(long raw)
    {
        var thrown = Assert.Throws<OverflowException>(() => DMath.Exp(Fixed64.FromRaw(raw)));

        Assert.That(thrown!.Message, Does.Contain("DMath Exp"));
    }

    // The other end is not an overflow: zero is a value a Fixed64 holds, and it is the nearest one to the
    // true result, so the function answers rather than refusing. One step of the argument either side of the
    // boundary is the whole difference between the smallest answer there is and no answer at all.
    [TestCase(SmallestArgument, 1L)]
    [TestCase(SmallestArgument + 1, 1L)]
    [TestCase(SmallestArgument - 1, 0L)]
    [TestCase(long.MinValue, 0L)]
    public void Exp_OfAnArgumentAtOrBelowTheSmallEnd_RoundsToTheNearestStepOrZero(long raw, long expected) =>
        Assert.That(DMath.Exp(Fixed64.FromRaw(raw)), Is.EqualTo(Fixed64.FromRaw(expected)));

    /// <summary>
    /// The arguments where the answer comes from the function's table alone, with nothing for the series to
    /// add: every whole number of 64ths from zero up to the last one below the logarithm of two. An entry
    /// that was mistyped or generated at the wrong scale shows up here as a result off the nearest step,
    /// which no other test in this fixture would see.
    /// </summary>
    [Test]
    public void Exp_AtEveryArgumentTheTableAnswersOnItsOwn_IsTheNearestStep()
    {
        var off = new List<string>();
        for (var sixtyFourths = 0; sixtyFourths < TableArgumentCount; sixtyFourths++)
        {
            var argument = Fixed64.FromRaw(sixtyFourths * ASixtyFourth);
            var error = AccuracyReference.ErrorInUlps(DMath.Exp(argument), AccuracyReference.Exp(argument));
            if (error != 0)
            {
                off.Add(FormattableString.Invariant($"{sixtyFourths}/64 off by {error}"));
            }
        }

        Assert.That(off, Is.Empty);
    }
}
