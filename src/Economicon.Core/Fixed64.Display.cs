// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Core;

public readonly partial struct Fixed64
{
    // Ten decimal places, always, zero-padded. The step between two values is 2⁻³², about 2.33·10⁻¹⁰, so nine
    // places would print neighbours alike and ten cannot: it is the fewest that gives every one of the 2⁶⁴
    // values its own text (work/m1-fixed-math/questions.md, A30).
    private const string PaddedToTenPlaces = "D10";

    // The first ten decimal digits of a fraction are its raw count times 10¹⁰ over 2³², and 10¹⁰/2³² is
    // 5¹⁰/2²², which a ulong holds all the way: 2³²·10¹⁰ is four times past ulong.MaxValue while 2³²·5¹⁰ is
    // a thousandth of it.
    private const ulong TenthPowerOfFive = 9_765_625;
    private const int ShiftFromTenthPowerOfFive = 22;

    /// <summary>
    /// The value in decimal, to ten places, culture-invariant: <c>-267242409.5288888889</c>. Ten places is
    /// the fewest that tells two values apart, so no two values ever print alike. The places below the tenth
    /// are rounded into it, nearest and an exact half to the even place, as every rounded result here is.
    /// </summary>
    public override string ToString()
    {
        var negative = Raw < 0;

        // Unchecked: the lowest value's magnitude is 2⁶³, which no long holds and every ulong does.
        var magnitude = negative ? unchecked((ulong)-Raw) : (ulong)Raw;
        var sign = negative ? "-" : string.Empty;

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{sign}{magnitude >> 32}.{TenPlacesOf(magnitude & uint.MaxValue).ToString(PaddedToTenPlaces, CultureInfo.InvariantCulture)}");
    }

    /// <summary>
    /// The value as a <c>double</c>, for display only: a label, a chart, a log line a person reads. Never for
    /// arithmetic a result depends on - a double carries 53 significant bits where this carries 64, and
    /// floating-point arithmetic is not the same on every machine (.claude/rules/determinism.md). This is the
    /// one place floating point touches <see cref="Fixed64"/> at all.
    /// </summary>
    public static explicit operator double(Fixed64 value) => value.Raw / (double)RawOne;

    /// <summary>
    /// The value as a <c>float</c>, for presentation only: the form a GPU takes, which is why the published
    /// view data a frame draws from is written in it (work/m4-publication/progress.md, T2). Never for
    /// arithmetic a result depends on - a float carries 24 significant bits where this carries 64. Rounded
    /// to the nearest float, an exact half to the even one, and rounded once: a cast through the conversion
    /// to a <c>double</c> above would round twice and so sometimes the wrong way.
    /// </summary>
    public static explicit operator float(Fixed64 value) => value.Raw / (float)RawOne;

    // The fraction's first ten decimal places, nearest, an exact half to the even place. A fraction is under
    // one, and ten places of one is 10¹⁰, so the largest this gives is 9,999,999,998: rounding up can never
    // carry into the whole number, which is why ToString above adds the two parts without checking.
    private static ulong TenPlacesOf(ulong fraction)
    {
        var scaled = fraction * TenthPowerOfFive;
        var places = scaled >> ShiftFromTenthPowerOfFive;
        var rest = scaled & ((1UL << ShiftFromTenthPowerOfFive) - 1);
        const ulong Half = 1UL << (ShiftFromTenthPowerOfFive - 1);

        return rest > Half || (rest == Half && (places & 1) == 1) ? places + 1 : places;
    }
}
