// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;

namespace Economicon.Core;

public readonly partial struct Fixed64
{
    // Ten decimal places, always, zero-padded. The step between two values is 2⁻³², about 2.33·10⁻¹⁰, so nine
    // places would print neighbours alike and ten cannot: it is the fewest that gives every one of the 2⁶⁴
    // values its own text (work/m1-fixed-math/questions.md, A30).
    private const string PaddedToTenPlaces = "D10";

    private const int DecimalPlaces = 10;

    /// <summary>
    /// The characters the longest text takes: a sign, the ten digits of the lowest whole number, the point
    /// and the ten decimal places. A buffer this long always fits a value, so a caller that formats without
    /// allocating sizes its own buffer by it.
    /// </summary>
    public const int LongestText = 1 + 10 + 1 + DecimalPlaces;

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
        Span<char> text = stackalloc char[LongestText];
        var fitted = TryFormat(text, out var written);
        Debug.Assert(fitted, "A buffer of LongestText fits every value.");
        return new string(text[..written]);
    }

    /// <summary>
    /// Writes the same text as <see cref="ToString"/> to <paramref name="destination"/> without allocating,
    /// for a frame or a tick that formats values into a buffer of its own. Answers false and writes nothing
    /// when the buffer is too short; a buffer of <see cref="LongestText"/> is always long enough.
    /// </summary>
    /// <param name="destination">The characters the text is written to.</param>
    /// <param name="charsWritten">How many characters it took, 0 when it did not fit.</param>
    public bool TryFormat(Span<char> destination, out int charsWritten)
    {
        charsWritten = 0;
        var negative = Raw < 0;

        // Unchecked: the lowest value's magnitude is 2⁶³, which no long holds and every ulong does.
        var magnitude = negative ? unchecked((ulong)-Raw) : (ulong)Raw;

        // Written into a buffer of its own first, so a destination too short for the whole text is left
        // untouched rather than half filled.
        Span<char> text = stackalloc char[LongestText];
        var at = 0;
        if (negative)
        {
            text[at++] = '-';
        }

        _ = (magnitude >> 32).TryFormat(text[at..], out var wholeDigits, default, CultureInfo.InvariantCulture);
        at += wholeDigits;
        text[at++] = '.';
        _ = TenPlacesOf(magnitude & uint.MaxValue).TryFormat(
            text[at..], out var places, PaddedToTenPlaces, CultureInfo.InvariantCulture);
        at += places;

        if (destination.Length < at)
        {
            return false;
        }

        text[..at].CopyTo(destination);
        charsWritten = at;
        return true;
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
