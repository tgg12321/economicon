// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace Economicon.Core.Tests;

/// <summary>
/// What <see cref="Fixed64"/>'s exact operations are checked against: the raw values they are run over, and
/// the result an <see cref="Int128"/> says each must give.
/// </summary>
internal static class Fixed64Reference
{
    /// <summary>
    /// Both ends of the range and one step inside each, the steps around zero and around one in both signs,
    /// and two values with bits spread through the whole word.
    /// </summary>
    public static readonly long[] Raws =
    [
        long.MinValue,
        long.MinValue + 1,
        -(1L << 32) - 1,
        -(1L << 32),
        -(1L << 32) + 1,
        -1,
        0,
        1,
        (1L << 32) - 1,
        1L << 32,
        (1L << 32) + 1,
        0x1234_5678_9ABC_DEF0,
        -0x0FED_CBA9_8765_4321,
        long.MaxValue - 1,
        long.MaxValue,
    ];

    public static IEnumerable<TestCaseData> RawPairs() =>
        from left in Raws
        from right in Raws
        select new TestCaseData(left, right);

    /// <summary>
    /// The same pairs with the zero divisors left out, for an operation that has its own answer to a zero
    /// right-hand side.
    /// </summary>
    public static IEnumerable<TestCaseData> RawPairsWithNonZeroRight() =>
        from left in Raws
        from right in Raws
        where right != 0
        select new TestCaseData(left, right);

    /// <summary>
    /// What an operation whose exact result in raw steps is <paramref name="exact"/> must do: hold that result,
    /// or throw naming <paramref name="operation"/>. An <see cref="Int128"/> holds every sum, difference and
    /// negation of two <see cref="long"/>s exactly, so it answers both which result is right and whether there
    /// is one at all.
    /// </summary>
    public static IResolveConstraint TheResultOf(Int128 exact, string operation) =>
        exact >= long.MinValue && exact <= long.MaxValue
            ? Is.EqualTo((long)exact)
            : Throws.TypeOf<OverflowException>().With.Message.StartsWith($"Fixed64 {operation} overflowed");

    /// <summary>
    /// The raw result a multiply of <paramref name="leftRaw"/> and <paramref name="rightRaw"/> must give,
    /// before the range is considered: their exact product in 2⁻⁶⁴ steps brought back to 2⁻³² steps, rounded
    /// to the nearest step with a midway product going to the even neighbour. An <see cref="Int128"/> holds
    /// the product of two <see cref="long"/>s exactly (at most 2¹²⁶), so this is the exact answer and not an
    /// approximation of it. Written as floor-then-test-the-remainder, which is the textbook form and not the
    /// form <see cref="Fixed64"/> uses, so the two agreeing says something.
    /// </summary>
    public static Int128 ProductRoundedHalfToEven(long leftRaw, long rightRaw)
    {
        var product = (Int128)leftRaw * rightRaw;
        var steps = product >> 32;
        var discarded = product - (steps << 32);
        const long midway = 1L << 31;
        var roundsUp = discarded > midway || (discarded == midway && !Int128.IsEvenInteger(steps));

        return roundsUp ? steps + 1 : steps;
    }

    /// <summary>
    /// The raw result a divide of <paramref name="leftRaw"/> by <paramref name="rightRaw"/> must give, before
    /// the range is considered: the exact quotient of the left value's steps shifted up by 32 and the right
    /// value's steps, rounded to the nearest step with a midway quotient going to the even neighbour. The
    /// numerator is 96 bits at most, so an <see cref="Int128"/> holds it exactly and this is the exact answer
    /// and not an approximation of it. Written as floor-then-test-the-remainder, the same textbook shape as
    /// <see cref="ProductRoundedHalfToEven"/> and deliberately not the shape <see cref="Fixed64"/> uses.
    /// </summary>
    public static Int128 QuotientRoundedHalfToEven(long leftRaw, long rightRaw)
    {
        var numerator = (Int128)leftRaw << 32;
        var denominator = (Int128)rightRaw;
        var steps = numerator / denominator;
        var discarded = numerator - (steps * denominator);

        // Int128 division truncates towards zero; the floor is one step lower whenever a non-zero remainder
        // took the other sign from the denominator. After this, discarded / denominator sits in [0, 1).
        if (discarded != 0 && Int128.IsNegative(discarded) != Int128.IsNegative(denominator))
        {
            steps--;
            discarded += denominator;
        }

        var twiceDiscarded = Int128.Abs(discarded) * 2;
        var step = Int128.Abs(denominator);
        var roundsUp = twiceDiscarded > step || (twiceDiscarded == step && !Int128.IsEvenInteger(steps));

        return roundsUp ? steps + 1 : steps;
    }
}
