// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The four named ways a <see cref="Fixed64"/> comes out as a <see cref="long"/>, and the proof that they are
/// the only ones. Each is exact: it chooses which whole number a value becomes, and never changes the value's
/// magnitude by more than a step short of one.
/// </summary>
public class DMathToLongTests
{
    // 2^32 steps to the whole number, so a raw value of this is one and half of it is a half.
    private const long RawOne = 1L << 32;

    private const long RawHalf = 1L << 31;

    // Q32.32 leaves 32 bits for the whole number, sign included, so the whole numbers a Fixed64 holds are
    // exactly the ints (Fixed64.Conversions.cs).
    private const long LowestWholeNumber = int.MinValue;

    private const long HighestWholeNumber = int.MaxValue;

    // Fixed64.MaxValue is a step short of one above the highest whole number it holds, so rounding it up
    // gives a long that is not a Fixed64 at all. That is why these four return a long: the result has room
    // either way and nothing can wrap.
    private const long AboveTheHighestWholeNumber = HighestWholeNumber + 1L;

    private static readonly string[] TheFourNamedCalls = ["Ceiling", "Floor", "Round", "Truncate"];

    // Every integral type in the language, char included, plus the two 128-bit ones and the two native ones.
    // Listed rather than tested for with a predicate, so the one conversion out goal.md does allow - to a
    // double, for display, which T16 adds - is outside this check by construction and not by an exclusion
    // someone has to remember. A conversion to something outside the list, such as a BigInteger, would still
    // have to pass the declared public API, which only the owner changes.
    private static readonly Type[] IntegerTypes =
    [
        typeof(long), typeof(ulong), typeof(int), typeof(uint),
        typeof(short), typeof(ushort), typeof(sbyte), typeof(byte), typeof(char),
        typeof(nint), typeof(nuint), typeof(Int128), typeof(UInt128),
    ];

    [TestCase(0L, 0L)]
    [TestCase(1L, 0L)]
    [TestCase(-1L, -1L)]
    [TestCase(RawHalf, 0L)]
    [TestCase(-RawHalf, -1L)]
    [TestCase(RawOne, 1L)]
    [TestCase(-RawOne, -1L)]
    [TestCase(RawOne + RawHalf, 1L)]
    [TestCase(-(RawOne + RawHalf), -2L)]
    [TestCase(long.MinValue, LowestWholeNumber)]
    [TestCase(long.MaxValue, HighestWholeNumber)]
    public void Floor_OfAFixed64_IsTheWholeNumberAtOrBelowIt(long raw, long expected) =>
        Assert.That(DMath.Floor(Fixed64.FromRaw(raw)), Is.EqualTo(expected));

    [TestCase(0L, 0L)]
    [TestCase(1L, 1L)]
    [TestCase(-1L, 0L)]
    [TestCase(RawHalf, 1L)]
    [TestCase(-RawHalf, 0L)]
    [TestCase(RawOne, 1L)]
    [TestCase(-RawOne, -1L)]
    [TestCase(RawOne + RawHalf, 2L)]
    [TestCase(-(RawOne + RawHalf), -1L)]
    [TestCase(long.MinValue, LowestWholeNumber)]
    [TestCase(long.MaxValue, AboveTheHighestWholeNumber)]
    public void Ceiling_OfAFixed64_IsTheWholeNumberAtOrAboveIt(long raw, long expected) =>
        Assert.That(DMath.Ceiling(Fixed64.FromRaw(raw)), Is.EqualTo(expected));

    [TestCase(0L, 0L)]
    [TestCase(1L, 0L)]
    [TestCase(-1L, 0L)]
    [TestCase(RawHalf, 0L)]
    [TestCase(-RawHalf, 0L)]
    [TestCase(RawOne, 1L)]
    [TestCase(-RawOne, -1L)]
    [TestCase(RawOne + RawHalf, 1L)]
    [TestCase(-(RawOne + RawHalf), -1L)]
    [TestCase(long.MinValue, LowestWholeNumber)]
    [TestCase(long.MaxValue, HighestWholeNumber)]
    public void Truncate_OfAFixed64_DropsItsFraction(long raw, long expected) =>
        Assert.That(DMath.Truncate(Fixed64.FromRaw(raw)), Is.EqualTo(expected));

    // Nowhere near a half, on each side.
    [TestCase(0L, 0L)]
    [TestCase(1L, 0L)]
    [TestCase(-1L, 0L)]
    [TestCase(RawOne, 1L)]
    [TestCase(-RawOne, -1L)]
    [TestCase(RawHalf + 1, 1L)]
    [TestCase(-(RawHalf + 1), -1L)]
    [TestCase(RawHalf - 1, 0L)]
    [TestCase(-(RawHalf - 1), 0L)]
    [TestCase(long.MinValue, LowestWholeNumber)]
    [TestCase(long.MaxValue, AboveTheHighestWholeNumber)]
    public void Round_OfAFixed64_IsTheNearestWholeNumber(long raw, long expected) =>
        Assert.That(DMath.Round(Fixed64.FromRaw(raw)), Is.EqualTo(expected));

    // Exactly midway, where the goal's rule applies: the even neighbour wins. Both ways in both signs, so a
    // Round that always went up, always went down, or always went away from zero fails here.
    [TestCase(RawHalf, 0L)]
    [TestCase(-RawHalf, 0L)]
    [TestCase(RawOne + RawHalf, 2L)]
    [TestCase(-(RawOne + RawHalf), -2L)]
    [TestCase((2 * RawOne) + RawHalf, 2L)]
    [TestCase(-((2 * RawOne) + RawHalf), -2L)]
    [TestCase((3 * RawOne) + RawHalf, 4L)]
    [TestCase(-((3 * RawOne) + RawHalf), -4L)]
    public void Round_OfAFixed64_ExactlyMidway_GoesToTheEvenNeighbour(long raw, long expected) =>
        Assert.That(DMath.Round(Fixed64.FromRaw(raw)), Is.EqualTo(expected));

    // goal.md: converting out to a long happens only through named calls. A conversion operator would be a
    // second way out with a rounding rule of its own, and the compiler would apply it without the caller
    // writing anything - which is how a sim silently drops a fraction. Reflection rather than a reading of
    // the declared API, so the check fails the moment one is written.
    [Test]
    public void Fixed64_HasNoConversionOperatorToAnInteger()
    {
        var conversions = typeof(Fixed64)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.Name is "op_Explicit" or "op_Implicit")
            .Where(method => IntegerTypes.Contains(method.ReturnType))
            .Select(method => method.ToString());

        Assert.That(conversions, Is.Empty);
    }

    // The companion to the check above: the way out is these four names and no others, so a fifth added
    // without a rounding rule of its own recorded is noticed here. A call that turns a Fixed64 into a long
    // takes the one value and nothing else, which is what singles these four out from a helper that applies a
    // rate to an amount - that takes the amount too, and is a calculation rather than a way out.
    [Test]
    public void DMath_TakesAFixed64OutToALong_ThroughFourNamedCallsOnly()
    {
        var names = typeof(DMath)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.ReturnType == typeof(long))
            .Where(method => method.GetParameters() is [{ ParameterType: var only }] && only == typeof(Fixed64))
            .Select(method => method.Name)
            .Order(StringComparer.Ordinal);

        Assert.That(names, Is.EqualTo(TheFourNamedCalls));
    }
}
