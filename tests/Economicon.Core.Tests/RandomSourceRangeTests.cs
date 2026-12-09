// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

// The range draw: a long in [minimum, maximum), every value in the span equally likely. The method is
// Lemire's nearly divisionless one (work/m1-rng-ids/progress.md, T6), so what these tests hold it to is the
// method's two promises - a result inside the span for every key, and the redraw that makes the values
// equally likely actually running when the span is wide enough to need it.
public class RandomSourceRangeTests
{
    private const int Keys = 10_000;

    // A span of 2^63 + 1 - [long.MinValue, 1) - puts the method's rejection threshold at 2^63 - 1, so about
    // half of all keys have their first word refused and draw a second. It is the only shape of span that
    // reaches the redraw at all: under 2^62 wide, a redraw is about as likely as a hash collision.
    private const long WideSpanMinimum = long.MinValue;
    private const long WideSpanMaximum = 1;

    // The two entities tmp/t6/reference.py (a second implementation of the method, in Python, from the
    // paper's listing) found under that span: entity 0's first word is accepted, entity 3's is refused.
    private const long EntityWhoseFirstWordIsTaken = 0;
    private const long EntityWhoseFirstWordIsRefused = 3;

    private const int MostWordsLookedFor = 8;

    private static readonly WorldSeed Seed = new(99);
    private static readonly NamespacedId System = new("engine:rng-draws");

    // The numbers a second implementation of the method produced from the paper's listing, in Python
    // (tmp/t6/reference.py), rather than the numbers this code happens to give: a mistranscribed step would
    // otherwise be pinned as if it were the method.
    [TestCase(7L, 8L, 7L)]
    [TestCase(1L, 7L, 3L)]
    [TestCase(0L, 1_000_000L, 391_272L)]
    [TestCase(-1_000L, 1_000L, -218L)]
    [TestCase(long.MinValue, long.MaxValue, -2_005_662_148_988_930_144L)]
    public void NextLong_OfAKeyNamedInTheTest_IsTheNumberEveryMachineAgreesOn(
        long minimum,
        long maximum,
        long expected)
    {
        var source = RandomSource.ForEntity(Seed, System, entity: 42, tick: 1_000);

        var drawn = source.NextLong(minimum, maximum);

        Assert.That(drawn, Is.EqualTo(expected));
    }

    // A span of one value has nothing to choose, and the method must still take it rather than divide by a
    // width of one or fall off the end of the span.
    [Test]
    public void NextLong_OfASpanOfOneValue_IsThatValue()
    {
        var drawn = DrawFromEveryKey(minimum: 7, maximum: 8);

        Assert.That(drawn, Is.All.EqualTo(7L));
    }

    // The whole span a long holds is 2^64 - 1 wide, one short of what an unsigned 64-bit width can say, so it
    // is where a width computed with the wrong signedness or an off-by-one would show.
    [Test]
    public void NextLong_OfTheWholeSpanALongHolds_IsInThatSpan()
    {
        var drawn = DrawFromEveryKey(long.MinValue, long.MaxValue);

        Assert.That(drawn, Is.All.InRange(long.MinValue, long.MaxValue - 1));
    }

    // Both signs have to come out of it: a result that was always positive would sit inside the span and
    // still be wrong.
    [Test]
    public void NextLong_OfTheWholeSpanALongHolds_ReachesBothSignsOverTenThousandKeys()
    {
        var drawn = DrawFromEveryKey(long.MinValue, long.MaxValue);

        Assert.Multiple(() =>
        {
            Assert.That(drawn, Has.Some.Negative);
            Assert.That(drawn, Has.Some.Positive);
        });
    }

    [TestCase(1L, 7L)]
    [TestCase(0L, 1_000_000L)]
    [TestCase(-1_000L, 1_000L)]
    [TestCase(long.MinValue, 1L)]
    [TestCase(long.MinValue + 1, long.MaxValue)]
    public void NextLong_OfEveryOneOfTenThousandKeys_IsInTheSpan(long minimum, long maximum)
    {
        var drawn = DrawFromEveryKey(minimum, maximum);

        Assert.That(drawn, Is.All.InRange(minimum, maximum - 1));
    }

    // A draw is a function of the key and the draw's number alone, redraws included: two sources handed the
    // same key must come back with the same number however many words the method took for it.
    [TestCase(1L, 7L)]
    [TestCase(long.MinValue, 1L)]
    public void NextLong_FromASecondSourceWithTheSameKey_IsTheSameNumber(long minimum, long maximum)
    {
        var first = RandomSource.ForEntity(Seed, System, EntityWhoseFirstWordIsRefused, tick: 1_000);
        var second = RandomSource.ForEntity(Seed, System, EntityWhoseFirstWordIsRefused, tick: 1_000);

        var firstDraw = first.NextLong(minimum, maximum);
        var secondDraw = second.NextLong(minimum, maximum);

        Assert.That(secondDraw, Is.EqualTo(firstDraw));
    }

    // The step that makes the values equally likely: the first word is refused and a second is drawn. The
    // test does not look inside the method - it reads how many of the stream's words the draw consumed,
    // which is what a redraw costs and what the next draw from the same source then sees.
    [Test]
    public void NextLong_OfTheKeyWhoseFirstWordIsRefused_TakesASecondWordAndStaysInTheSpan()
    {
        var source = RandomSource.ForEntity(Seed, System, EntityWhoseFirstWordIsRefused, tick: 1_000);

        var words = WordsTheRangeDrawTook(source, WideSpanMinimum, WideSpanMaximum);
        var drawn = source.NextLong(WideSpanMinimum, WideSpanMaximum);

        Assert.Multiple(() =>
        {
            Assert.That(words, Is.EqualTo(2));
            Assert.That(drawn, Is.InRange(WideSpanMinimum, WideSpanMaximum - 1));
        });
    }

    // The other side of the same measurement, so the one above is known to be discriminating: a key whose
    // first word is accepted takes exactly one.
    [Test]
    public void NextLong_OfTheKeyWhoseFirstWordIsTaken_TakesOneWord()
    {
        var source = RandomSource.ForEntity(Seed, System, EntityWhoseFirstWordIsTaken, tick: 1_000);

        var words = WordsTheRangeDrawTook(source, WideSpanMinimum, WideSpanMaximum);

        Assert.That(words, Is.EqualTo(1));
    }

    // "Nearly divisionless" is the method's promise and the reason it was chosen: for every span a game
    // actually asks for, no key redraws, so a system's position in its stream does not depend on the values
    // it drew.
    [Test]
    public void NextLong_OfASpanFarBelowTheWholeOne_TakesOneWordForEveryOneOfTenThousandKeys()
    {
        var words = WordsEveryKeysRangeDrawTook(minimum: 0, maximum: 1_000_000);

        Assert.That(words, Is.All.EqualTo(1));
    }

    [TestCase(5L, 5L)]
    [TestCase(5L, 4L)]
    [TestCase(long.MinValue, long.MinValue)]
    [TestCase(long.MaxValue, long.MinValue)]
    public void NextLong_WhenTheMaximumIsNotAboveTheMinimum_ThrowsNamingTheDraw(long minimum, long maximum)
    {
        var source = RandomSource.ForEntity(Seed, System, entity: 42, tick: 1_000);

        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => source.NextLong(minimum, maximum));

        Assert.That(thrown.Message, Does.Contain("NextLong"));
    }

    private static long[] DrawFromEveryKey(long minimum, long maximum)
    {
        var drawn = new long[Keys];
        for (var entity = 0; entity < Keys; entity++)
        {
            var source = RandomSource.ForEntity(Seed, System, entity, tick: 1_000);
            drawn[entity] = source.NextLong(minimum, maximum);
        }

        return drawn;
    }

    private static int[] WordsEveryKeysRangeDrawTook(long minimum, long maximum)
    {
        var words = new int[Keys];
        for (var entity = 0; entity < Keys; entity++)
        {
            var source = RandomSource.ForEntity(Seed, System, entity, tick: 1_000);
            words[entity] = WordsTheRangeDrawTook(source, minimum, maximum);
        }

        return words;
    }

    // How many of the stream's 64-bit words one range draw took, read through the public surface alone: the
    // draw leaves the source at word n, so the word it hands out next says which one n is.
    private static int WordsTheRangeDrawTook(RandomSource source, long minimum, long maximum)
    {
        var drawn = source;
        drawn.NextLong(minimum, maximum);
        var wordAfterTheDraw = drawn.NextBits();

        var walking = source;
        for (var words = 0; words < MostWordsLookedFor; words++)
        {
            if (walking.NextBits() == wordAfterTheDraw)
            {
                return words;
            }
        }

        return -1;
    }
}
