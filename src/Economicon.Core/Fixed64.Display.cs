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
    /// The most decimal places a value has: the ten below, which is the fewest that gives each of the 2⁶⁴
    /// values its own text. Whoever checks a count of places a file or a player wrote reads it from here.
    /// </summary>
    public const int MostPlaces = DecimalPlaces;

    /// <summary>
    /// The number of places that means every place the value has: the ten below, which is the fewest that
    /// gives each of the 2⁶⁴ values its own text. Pass it where a caller carries "as many places as it takes"
    /// alongside a count of places, such as a table column or a text's placeholder a pack wrote no places on.
    /// </summary>
    public const int EveryPlace = -1;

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

    /// <summary>
    /// Writes the value to <paramref name="decimalPlaces"/> decimal places without allocating, rounded to the
    /// nearest and an exact half to the even place, never cut: 1.9041704354 to two places is <c>1.90</c> and
    /// 0.9999999998 is <c>1.00</c>. Zero places writes no decimal point at all, and
    /// <see cref="EveryPlace"/> writes the whole text <see cref="TryFormat(Span{char}, out int)"/> does. A
    /// value that rounds to zero is written without a sign, so a price reads <c>0.00</c> and never
    /// <c>-0.00</c>; the value itself is untouched, as this is display only.
    /// </summary>
    /// <param name="destination">The characters the text is written to.</param>
    /// <param name="charsWritten">How many characters it took, 0 when it did not fit.</param>
    /// <param name="decimalPlaces">
    /// How many places to show, 0 to 10, or <see cref="EveryPlace"/> for every place the value has.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="decimalPlaces"/> is neither <see cref="EveryPlace"/> nor 0 to 10.
    /// </exception>
    public bool TryFormat(Span<char> destination, out int charsWritten, int decimalPlaces)
    {
        if (decimalPlaces == EveryPlace)
        {
            return TryFormat(destination, out charsWritten);
        }

        ArgumentOutOfRangeException.ThrowIfNegative(decimalPlaces);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(decimalPlaces, DecimalPlaces);

        charsWritten = 0;

        // Written into a buffer of its own first, so a destination too short for the whole text is left
        // untouched rather than half filled.
        Span<char> text = stackalloc char[LongestText];
        var at = WrittenRounded(text, decimalPlaces);
        if (destination.Length < at)
        {
            return false;
        }

        text[..at].CopyTo(destination);
        charsWritten = at;
        return true;
    }

    // The value rounded to that many places, written into a buffer long enough for every value, and how
    // many characters it took.
    private int WrittenRounded(Span<char> text, int decimalPlaces)
    {
        // Unchecked: the lowest value's magnitude is 2⁶³, which no long holds and every ulong does.
        var magnitude = Raw < 0 ? unchecked((ulong)-Raw) : (ulong)Raw;
        var fiveToThePlaces = PowerOfFive(decimalPlaces);
        var whole = magnitude >> 32;
        var places = PlacesOf(whole, magnitude & uint.MaxValue, decimalPlaces, fiveToThePlaces);

        // Rounding up at this few places can carry out of the fraction: 0.99 to one place is 1.0. One at
        // most, because the places are the fraction's own and a fraction is under one.
        if (places == fiveToThePlaces << decimalPlaces)
        {
            places = 0;
            whole++;
        }

        var at = 0;
        if (Raw < 0 && (whole != 0 || places != 0))
        {
            text[at++] = '-';
        }

        _ = whole.TryFormat(text[at..], out var wholeDigits, default, CultureInfo.InvariantCulture);
        at += wholeDigits;
        if (decimalPlaces == 0)
        {
            return at;
        }

        text[at++] = '.';
        WriteThePlaces(places, text.Slice(at, decimalPlaces));
        return at + decimalPlaces;
    }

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

    // The fraction's first <paramref name="decimalPlaces"/> places, nearest, an exact half to the even
    // place, worked out in one step rather than by rounding the ten places above again: rounding twice
    // would send 0.0449 to 0.05 by way of 0.045, which is the wrong neighbour. The digits are the fraction
    // times 10^p over 2³², and 10^p/2³² is 5^p/2^(32-p), which a ulong holds all the way: a fraction is
    // under 2³² and 2³²·5¹⁰ is a two-hundredth of ulong.MaxValue.
    private static ulong PlacesOf(ulong whole, ulong fraction, int decimalPlaces, ulong fiveToThePlaces)
    {
        var shift = 32 - decimalPlaces;
        var scaled = fraction * fiveToThePlaces;
        var places = scaled >> shift;
        var rest = scaled & ((1UL << shift) - 1);
        var half = 1UL << (shift - 1);

        // A tie goes to the even last digit of the number as shown, which at no places at all is the whole
        // number's own last digit and not a fraction digit there is none of: 1.5 shows as 2 and 2.5 as 2.
        var lastDigitIsOdd = ((decimalPlaces == 0 ? whole : places) & 1) == 1;
        return rest > half || (rest == half && lastDigitIsOdd) ? places + 1 : places;
    }

    // Worked out rather than read from a table: ten multiplications at most, and a static array of them
    // would be mutable state a simulation assembly may not hold (.claude/rules/determinism.md).
    private static ulong PowerOfFive(int exponent)
    {
        var power = 1UL;
        for (var step = 0; step < exponent; step++)
        {
            power *= 5;
        }

        return power;
    }

    // The places as exactly that many digits, so one that rounded to nothing is still written: 1.90 keeps
    // its second place. Written digit by digit, because a count of places is no compile-time format string
    // and asking for one would mean a string per call.
    private static void WriteThePlaces(ulong places, Span<char> into)
    {
        for (var at = into.Length - 1; at >= 0; at--)
        {
            into[at] = (char)('0' + (int)(places % 10));
            places /= 10;
        }
    }
}
