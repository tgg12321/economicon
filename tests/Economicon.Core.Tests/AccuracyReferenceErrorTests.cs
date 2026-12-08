// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// How far a <see cref="Fixed64"/> result is from the reference, counted in the last place a Fixed64 has:
/// zero for the value nearest the reference, and a step for each step away from it.
/// </summary>
public class AccuracyReferenceErrorTests
{
    // One unit of Fixed64's last place, in the reference's own steps: 2⁻³² is 2⁹⁶ steps of 2⁻¹²⁸.
    private static readonly BigInteger AUnitOfTheLastPlace = BigInteger.One << (AccuracyReference.FractionBits - 32);

    [Test]
    public void ErrorInUlps_ForTheValueNearestTheReference_IsZero()
    {
        var justAboveOne = AccuracyReference.One + (AUnitOfTheLastPlace / 4);

        Assert.That(AccuracyReference.ErrorInUlps(Fixed64.One, justAboveOne), Is.EqualTo((Int128)0));
    }

    [TestCase(1, 1)]
    [TestCase(-1, -1)]
    [TestCase(7, 7)]
    public void ErrorInUlps_ForAResultStepsFromTheNearestValue_CountsThoseSteps(int steps, int expected)
    {
        var result = Fixed64.FromRaw(Fixed64.One.Raw + steps);

        Assert.That(
            AccuracyReference.ErrorInUlps(result, AccuracyReference.One), Is.EqualTo((Int128)expected));
    }

    // A logarithm below one is negative, so the nearest value has to be found on that side too. The floor of
    // a negative reference is the value below it, and a fraction of three quarters of a step puts the nearest
    // value above the floor.
    [Test]
    public void ErrorInUlps_ForANegativeReference_CountsFromTheValueNearestIt()
    {
        var justBelowMinusOne = -AccuracyReference.One - (AUnitOfTheLastPlace / 4);
        var minusOne = -Fixed64.One;

        Assert.That(AccuracyReference.ErrorInUlps(minusOne, justBelowMinusOne), Is.EqualTo((Int128)0));
        Assert.That(
            AccuracyReference.ErrorInUlps(Fixed64.FromRaw(minusOne.Raw - 1), justBelowMinusOne),
            Is.EqualTo((Int128)(-1)));
    }

    // The reference carries its own uncertainty, so a true result sitting within that of the midway point
    // between two Fixed64 values leaves no way to say which of them is the correctly rounded one. Saying so
    // is the only honest answer; a test that quietly picked one would be asserting the wrong thing.
    [TestCase(0)]
    [TestCase(AccuracyReference.Uncertainty)]
    [TestCase(-AccuracyReference.Uncertainty)]
    public void ErrorInUlps_ForAReferenceTooCloseToMidwayToCall_ThrowsRatherThanChoosing(int stepsFromMidway)
    {
        var midway = AccuracyReference.One + (AUnitOfTheLastPlace / 2) + stepsFromMidway;

        Assert.That(
            () => AccuracyReference.ErrorInUlps(Fixed64.One, midway),
            Throws.TypeOf<InvalidOperationException>().With.Message.Contains("midway"));
    }

    [TestCase(AccuracyReference.Uncertainty + 1, 0)]
    [TestCase(-AccuracyReference.Uncertainty - 1, 1)]
    public void ErrorInUlps_ForAReferenceJustPastThatOfMidway_CountsFromTheNearerValue(
        int stepsFromMidway, int expected)
    {
        var pastMidway = AccuracyReference.One + (AUnitOfTheLastPlace / 2) + stepsFromMidway;
        var stepAboveOne = Fixed64.FromRaw(Fixed64.One.Raw + 1);

        Assert.That(AccuracyReference.ErrorInUlps(stepAboveOne, pastMidway), Is.EqualTo((Int128)expected));
    }

    // A reference above every value a Fixed64 holds has no nearest value at all, which is what an exponential
    // past the range gives. The accuracy tests ask for a throw there instead of a result.
    [Test]
    public void ErrorInUlps_ForAReferenceOutsideTheRangeAFixed64Holds_Throws()
    {
        var pastTheTop = ((BigInteger)long.MaxValue + 1) << (AccuracyReference.FractionBits - 32);

        Assert.That(
            () => AccuracyReference.ErrorInUlps(Fixed64.MaxValue, pastTheTop),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("outside the range"));
    }
}
