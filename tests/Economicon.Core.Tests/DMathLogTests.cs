// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The natural logarithm of a <see cref="Fixed64"/>: the nearest step over the whole range it takes, and a
/// refusal at and below zero, which has no real logarithm. The error over that range is measured in the
/// accuracy fixture; these are the cases a reader can check by hand.
/// </summary>
public class DMathLogTests
{
    // 2^32 steps to the whole number, so a raw value of this is one.
    private const long RawOne = 1L << 32;

    // The 64 raws where the function's table is all there is to the answer - the whole numbers of 64ths from
    // one up to just under two, for which nothing is left over for the series to approximate.
    private const int TableArgumentCount = 64;

    private const long ASixtyFourthOfOne = 1L << 26;

    [Test]
    public void Log_OfOne_IsExactlyZero() => Assert.That(DMath.Log(Fixed64.One), Is.EqualTo(Fixed64.Zero));

    // The expected raws are the natural logarithm of each value, times 2³², rounded half to even over exact
    // integers in Python - the same quantity the reference computes and a different implementation of it.
    // Both ends are here because the result's size is not what the rounding has to carry: a logarithm is
    // never larger than 22, so the hard cases are where it is smallest, just either side of one.
    [TestCase(2L * RawOne, 2_977_044_472L)]
    [TestCase(3L * RawOne, 4_718_503_851L)]
    [TestCase(10L * RawOne, 9_889_527_671L)]
    [TestCase(100L * RawOne, 19_779_055_341L)]
    [TestCase(1000L * RawOne, 29_668_583_012L)]
    [TestCase(RawOne / 2, -2_977_044_472L)]
    [TestCase(1L << 62, 89_311_334_155L)]
    public void Log_OfAValueAReaderCanCheck_IsTheNearestStep(long raw, long expected) =>
        Assert.That(DMath.Log(Fixed64.FromRaw(raw)), Is.EqualTo(Fixed64.FromRaw(expected)));

    /// <summary>
    /// A step either side of one, where the logarithm is one step either side of zero. This is where a method
    /// that only promises a relative error fails: the whole numbers of logarithms of two taken out and added
    /// back cancel to nothing here, and what survives is the last place of the answer.
    /// </summary>
    [TestCase(RawOne - 1, -1L)]
    [TestCase(RawOne + 1, 1L)]
    public void Log_OfAValueAStepFromOne_IsAStepFromZero(long raw, long expected) =>
        Assert.That(DMath.Log(Fixed64.FromRaw(raw)), Is.EqualTo(Fixed64.FromRaw(expected)));

    /// <summary>
    /// Both ends of the range, which no result can leave: the logarithm of the smallest value a
    /// <see cref="Fixed64"/> holds is -22.18 and of the largest 21.49, so <see cref="DMath.Log"/> is the one
    /// approximated function here that cannot overflow.
    /// </summary>
    [TestCase(1L, -95_265_423_098L)]
    [TestCase(2L, -92_288_378_626L)]
    [TestCase(long.MaxValue, 92_288_378_626L)]
    [TestCase(long.MaxValue - 1, 92_288_378_626L)]
    public void Log_AtTheEndsOfTheRange_IsTheNearestStep(long raw, long expected) =>
        Assert.That(DMath.Log(Fixed64.FromRaw(raw)), Is.EqualTo(Fixed64.FromRaw(expected)));

    /// <summary>
    /// The logarithm of the largest value a <see cref="Fixed64"/> holds is the largest argument
    /// <see cref="DMath.Exp"/> answers, and it must be: above that argument the exponential's result is past
    /// the top of the range, which is the value this is the logarithm of. The two functions were written
    /// from different series and neither reads the other's constant, so this holds both of them at once.
    /// </summary>
    [Test]
    public void Log_OfTheLargestValue_IsTheLargestArgumentExpAnswers()
    {
        var largest = DMath.Log(Fixed64.FromRaw(long.MaxValue));

        Assert.Multiple(() =>
        {
            Assert.That(DMath.Exp(largest), Is.EqualTo(Fixed64.FromRaw(9_223_372_035_981_320_729L)));
            Assert.That(
                () => DMath.Exp(Fixed64.FromRaw(largest.Raw + 1)), Throws.TypeOf<OverflowException>());
        });
    }

    /// <summary>
    /// The logarithm of two, which <see cref="DMath.Exp"/> takes back to exactly two. Of every argument it
    /// is the one that drives the reduction hardest in both directions: here it is the whole logarithm of
    /// two that comes out with nothing left over.
    /// </summary>
    [Test]
    public void Log_OfTwo_IsTheArgumentExpTakesBackToTwo()
    {
        var logarithmOfTwo = DMath.Log(Fixed64.FromRaw(2 * RawOne));

        Assert.Multiple(() =>
        {
            Assert.That(logarithmOfTwo, Is.EqualTo(Fixed64.FromRaw(2_977_044_472L)));
            Assert.That(DMath.Exp(logarithmOfTwo), Is.EqualTo(Fixed64.FromRaw(2 * RawOne)));
        });
    }

    [TestCase(0L)]
    [TestCase(-1L)]
    [TestCase(-RawOne)]
    [TestCase(long.MinValue)]
    public void Log_OfAValueWithNoRealLogarithm_ThrowsNamingTheFunction(long raw)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => DMath.Log(Fixed64.FromRaw(raw)));

        Assert.That(thrown!.Message, Does.Contain("DMath Log"));
    }

    /// <summary>
    /// The arguments where the answer comes from the function's table alone, with nothing for the series to
    /// add: every whole number of 64ths from one up to just under two. An entry that was mistyped or
    /// generated at the wrong scale shows up here as a result off the nearest step, which no other test in
    /// this fixture would see.
    /// </summary>
    [Test]
    public void Log_AtEveryArgumentTheTableAnswersOnItsOwn_IsTheNearestStep()
    {
        var off = new List<string>();
        for (var sixtyFourths = 0; sixtyFourths < TableArgumentCount; sixtyFourths++)
        {
            var argument = Fixed64.FromRaw(RawOne + (sixtyFourths * ASixtyFourthOfOne));
            var error = AccuracyReference.ErrorInUlps(DMath.Log(argument), AccuracyReference.Log(argument));
            if (error != 0)
            {
                off.Add(FormattableString.Invariant($"1 + {sixtyFourths}/64 off by {error}"));
            }
        }

        Assert.That(off, Is.Empty);
    }
}
