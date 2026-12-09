// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

// The fraction draw: a Fixed64 in [0, 1), one of the 2^32 steps of 2^-32 that fit under one. It is the draw a
// chance is taken with, so what these tests hold it to is the span it never leaves, both its ends being
// reachable, and the same step coming out of a key on every machine.
public class RandomSourceFractionTests
{
    private const int Keys = 10_000;

    // The raw count of 2^-32 steps in one, so a legal fraction's raw value is below it.
    private const long StepsInOne = 1L << 32;

    // The two entities tmp/t7/search found by sweeping the first 2^32 entity numbers of this key for a word
    // whose top 32 bits are all zero and one whose top 32 bits are all one: the only way to reach the ends of
    // a span of 2^32 steps is to name a key that lands there, since one key in 4 billion does.
    private const long EntityOfTheLowestStep = 3_818_938_807L;
    private const long EntityOfTheHighestStep = 1_820_458_135L;
    private const ulong SearchSeed = 20_261_208UL;
    private const long SearchTick = 1_000L;

    private static readonly NamespacedId SearchSystem = new("engine:growth");

    private static readonly WorldSeed Seed = new(99);
    private static readonly NamespacedId System = new("engine:rng-draws");

    // The steps every machine, every process and every build must agree on. Each one is the top half of a word
    // RandomSourceTests already pins to a second implementation of the fold and of squares64 written in
    // another language (work/m1-rng-ids/progress.md, T5), so these rows are not numbers this code chose for
    // itself, and a draw built on the other half of the word - or on the whole of it - fails them.
    [TestCase(99UL, "engine:rng-draws", 42L, 1_000L, 0x642A_74E6L)]
    [TestCase(0UL, "engine:rng-draws", 0L, 0L, 0xAE88_F0E6L)]
    [TestCase(ulong.MaxValue, "engine:rng-draws", -1L, long.MaxValue, 0x95E4_DB38L)]
    [TestCase(7UL, "testmod:pricing", 1_000_000L, 123_456_789L, 0xE3AE_13BFL)]
    public void NextFraction_OfAKeyNamedInTheTest_IsTheStepEveryMachineAgreesOn(
        ulong seed,
        string system,
        long entity,
        long tick,
        long expectedSteps)
    {
        var source = RandomSource.ForEntity(new WorldSeed(seed), new NamespacedId(system), entity, tick);

        var drawn = source.NextFraction();

        Assert.That(drawn, Is.EqualTo(Fixed64.FromRaw(expectedSteps)));
    }

    // A fraction outside [0, 1) would be a chance above certainty or a negative one, and a caller comparing a
    // draw against a rate has no way to notice.
    [Test]
    public void NextFraction_OfEveryOneOfTenThousandKeys_IsAtLeastZeroAndBelowOne()
    {
        var drawn = DrawFromEveryKey();

        Assert.Multiple(() =>
        {
            Assert.That(drawn, Is.All.GreaterThanOrEqualTo(Fixed64.Zero));
            Assert.That(drawn, Is.All.LessThan(Fixed64.One));
        });
    }

    // Both ends of the span have to be reachable: a draw that can never be zero makes a chance of 2^-32 of
    // nothing, and one that stops a step short of one makes the top of every range unreachable.
    [Test]
    public void NextFraction_OfTheKeyWhoseWordStartsWithZeroes_IsTheLowestStep()
    {
        var source = RandomSource.ForEntity(
            new WorldSeed(SearchSeed), SearchSystem, EntityOfTheLowestStep, SearchTick);

        Assert.That(source.NextFraction(), Is.EqualTo(Fixed64.Zero));
    }

    [Test]
    public void NextFraction_OfTheKeyWhoseWordStartsWithOnes_IsTheHighestStep()
    {
        var source = RandomSource.ForEntity(
            new WorldSeed(SearchSeed), SearchSystem, EntityOfTheHighestStep, SearchTick);

        Assert.That(source.NextFraction(), Is.EqualTo(Fixed64.FromRaw(StepsInOne - 1)));
    }

    // Every step of the span, not a coarser grid: a draw that dropped the low bits of the fraction would stay
    // inside [0, 1) and pass every test above while handing out a few thousand distinct values.
    [Test]
    public void NextFraction_OverTenThousandKeys_IsTenThousandDifferentSteps()
    {
        var drawn = DrawFromEveryKey();

        Assert.That(drawn, Is.Unique);
    }

    // The draw takes exactly one word, as the range draw does for every span a game asks for, so a system's
    // position in its stream does not depend on what it drew (work/m1-rng-ids/progress.md, T6).
    [Test]
    public void NextFraction_TakesOneWordOfTheStream()
    {
        var drawnFrom = RandomSource.ForEntity(Seed, System, entity: 42, tick: 1_000);
        var fresh = RandomSource.ForEntity(Seed, System, entity: 42, tick: 1_000);
        fresh.NextBits();

        drawnFrom.NextFraction();

        Assert.That(drawnFrom.NextBits(), Is.EqualTo(fresh.NextBits()));
    }

    // The same key gives the same step however often it is asked, which is what makes a replay repeat a
    // chance the player saw.
    [Test]
    public void NextFraction_FromASecondSourceWithTheSameKey_IsTheSameStep()
    {
        var first = RandomSource.ForEntity(Seed, System, entity: 42, tick: 1_000);
        var second = RandomSource.ForEntity(Seed, System, entity: 42, tick: 1_000);

        Assert.That(second.NextFraction(), Is.EqualTo(first.NextFraction()));
    }

    private static Fixed64[] DrawFromEveryKey()
    {
        var drawn = new Fixed64[Keys];
        for (var entity = 0; entity < Keys; entity++)
        {
            var source = RandomSource.ForEntity(Seed, System, entity, tick: 1_000);
            drawn[entity] = source.NextFraction();
        }

        return drawn;
    }
}
