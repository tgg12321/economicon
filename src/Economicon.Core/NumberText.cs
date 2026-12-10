// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// Reads the decimal text a content file holds into the engine's exact numbers: a <see cref="Fixed64"/> for
/// prices, rates and ratios, and a <see cref="long"/> for counts and money. Every digit is read over whole
/// numbers, so <c>0.1</c> arrives at the same step on every machine, and a text no value can hold is refused
/// naming the reason rather than quietly rounded. This is the inverse of <see cref="Fixed64.ToString"/>: the
/// text that prints is the text that reads back.
/// </summary>
/// <remarks>
/// The grammar is JSON's number grammar without its exponent form: an optional minus sign, a whole part of
/// one digit or of several that do not start with a zero, and an optional decimal point with at least one
/// digit after it. A whole-number field takes no point at all. The choices behind that are in
/// work/m3-defs-binding/progress.md (T1).
/// </remarks>
public static class NumberText
{
    /// <summary>
    /// The most digits a number's text may hold, its sign and point aside. Reading a tie exactly needs every
    /// digit, so the count an untrusted file can ask the parser to work through has a bound.
    /// </summary>
    public const int MaxDigits = 256;

    /// <summary>
    /// What <paramref name="fault"/> says to the person who has to fix the file: a clause a content error puts
    /// after the text it refused, in plain words rather than the name of the reason.
    /// </summary>
    public static string SaidPlainly(NumberTextFault fault) => fault switch
    {
        NumberTextFault.None => "it was read",
        NumberTextFault.Empty => "there is no number here at all",
        NumberTextFault.SignWithoutDigits => "a minus sign needs a number after it",
        NumberTextFault.UnexpectedCharacter =>
            "a number is a minus sign, digits and at most one point, and nothing else",
        NumberTextFault.MoreThanOnePoint => "a number has at most one decimal point",
        NumberTextFault.NoDigitBeforeThePoint => "a number starts with a digit, so write 0.5 and not .5",
        NumberTextFault.NoDigitAfterThePoint => "a decimal point needs a digit after it",
        NumberTextFault.LeadingZero => "a number of more than one digit does not start with a zero",
        NumberTextFault.ExponentNotAccepted => "write the number out in full, not as a power of ten",
        NumberTextFault.PointInAWholeNumber => "a count is a whole number, so it holds no decimal point",
        NumberTextFault.TooManyDigits =>
            FormattableString.Invariant($"a number holds at most {MaxDigits} digits"),
        _ => "no value this field can hold is that large",
    };

    // The decimal fraction is held in limbs of nine digits, the most a uint can double without carrying out
    // of itself: 2*(10^9-1)+1 is under 2^31.
    private const int DigitsPerLimb = 9;
    private const uint LimbScale = 1_000_000_000;
    private const int MostFractionLimbs = (MaxDigits + DigitsPerLimb - 1) / DigitsPerLimb;

    // Q32.32: 32 binary places to the fraction, and 2^32 steps to the whole number.
    private const int FractionPlaces = 32;

    // The whole numbers a Fixed64 holds run to 2^31 in magnitude, which is ten digits, and the whole numbers
    // a long holds run to 2^63, which is nineteen. A longer whole part is out of range before it is read, so
    // what is read always fits a ulong.
    private const int MostWholeDigitsOfAStep = 10;
    private const int MostWholeDigitsOfACount = 19;
    private const ulong WholeLimitOfAStep = 1UL << 31;

    // 2^63: the magnitude of the lowest long, which is one past the highest.
    private const ulong LowestMagnitude = 1UL << 63;

    /// <summary>
    /// Reads <paramref name="text"/> as the <see cref="Fixed64"/> nearest the value it names, an exact half
    /// to the even step. Culture-invariant: the point is a point and the sign is a minus wherever this runs.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> and the value, or <see langword="false"/> and the reason in
    /// <paramref name="fault"/>.
    /// </returns>
    public static bool TryParseFixed64(ReadOnlySpan<char> text, out Fixed64 value, out NumberTextFault fault)
    {
        value = default;
        fault = Scan(text, out var parts);
        if (fault != NumberTextFault.None)
        {
            return false;
        }

        if (parts.Whole.Length > MostWholeDigitsOfAStep)
        {
            fault = NumberTextFault.OutOfRange;
            return false;
        }

        var whole = MagnitudeOf(parts.Whole);
        if (whole > WholeLimitOfAStep)
        {
            fault = NumberTextFault.OutOfRange;
            return false;
        }

        var places = BinaryPlacesOf(parts.Fraction, out var nextPlace, out var anythingPastIt);

        // Nearest, and an exact half to the even step, as every rounded Fixed64 result is: round up only when
        // the place past the last is set and either something is left past it or the last place is odd. This
        // is ShouldRoundUp in dotnet/runtime's Number.NumberToFloatingPointBits.
        var roundUp = nextPlace && (anythingPastIt || (places & 1) == 1);

        // The whole part is at most 2^31 and the fraction at most 2^32, so the magnitude is at most 2^63+2^32
        // and a ulong holds it however the rounding went.
        var magnitude = (whole << FractionPlaces) + places + (roundUp ? 1UL : 0UL);
        if (!TryHold(magnitude, parts.Negative, out var raw, out fault))
        {
            return false;
        }

        value = Fixed64.FromRaw(raw);
        return true;
    }

    /// <summary>
    /// Reads <paramref name="text"/> as a whole number. A whole-number field takes no decimal point, not even
    /// one with nothing but zeros after it, so a count written as a fraction is a fault and never a rounding.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> and the value, or <see langword="false"/> and the reason in
    /// <paramref name="fault"/>.
    /// </returns>
    public static bool TryParseWhole(ReadOnlySpan<char> text, out long value, out NumberTextFault fault)
    {
        value = 0;
        fault = Scan(text, out var parts);
        if (fault != NumberTextFault.None)
        {
            return false;
        }

        if (parts.HasPoint)
        {
            fault = NumberTextFault.PointInAWholeNumber;
            return false;
        }

        if (parts.Whole.Length > MostWholeDigitsOfACount)
        {
            fault = NumberTextFault.OutOfRange;
            return false;
        }

        return TryHold(MagnitudeOf(parts.Whole), parts.Negative, out value, out fault);
    }

    // A magnitude and its sign as the long that counts it, or out of range. The lowest long's magnitude is
    // 2^63, which no long holds and every ulong does, so negating it is unchecked by necessity.
    private static bool TryHold(ulong magnitude, bool negative, out long value, out NumberTextFault fault)
    {
        value = 0;
        if (magnitude > (negative ? LowestMagnitude : long.MaxValue))
        {
            fault = NumberTextFault.OutOfRange;
            return false;
        }

        value = unchecked(negative ? -(long)magnitude : (long)magnitude);
        fault = NumberTextFault.None;
        return true;
    }

    // The text split into the parts a number is made of, or the reason it is not a number.
    private static NumberTextFault Scan(ReadOnlySpan<char> text, out DecimalParts parts)
    {
        parts = default;
        if (text.IsEmpty)
        {
            return NumberTextFault.Empty;
        }

        var negative = text[0] == '-';
        var body = negative ? text[1..] : text;
        if (body.IsEmpty)
        {
            return NumberTextFault.SignWithoutDigits;
        }

        var fault = FindThePoint(body, out var point);
        if (fault != NumberTextFault.None)
        {
            return fault;
        }

        var whole = point < 0 ? body : body[..point];
        var fraction = point < 0 ? default : body[(point + 1)..];
        parts = new DecimalParts(negative, whole, fraction, point >= 0);
        return ReasonThePartsAreNotANumber(parts);
    }

    private static NumberTextFault ReasonThePartsAreNotANumber(DecimalParts parts)
    {
        // A whole part is empty only when the point is the first character the sign leaves.
        if (parts.Whole.IsEmpty)
        {
            return NumberTextFault.NoDigitBeforeThePoint;
        }

        if (parts.HasPoint && parts.Fraction.IsEmpty)
        {
            return NumberTextFault.NoDigitAfterThePoint;
        }

        if (parts.Whole.Length > 1 && parts.Whole[0] == '0')
        {
            return NumberTextFault.LeadingZero;
        }

        return parts.Whole.Length + parts.Fraction.Length > MaxDigits
            ? NumberTextFault.TooManyDigits
            : NumberTextFault.None;
    }

    // Where the one decimal point is, or -1 for a whole number: everything else in the text has to be a
    // digit, and a character that could only be a number in another grammar says so rather than being odd.
    private static NumberTextFault FindThePoint(ReadOnlySpan<char> body, out int point)
    {
        point = -1;
        for (var at = 0; at < body.Length; at++)
        {
            var character = body[at];
            if (character is >= '0' and <= '9')
            {
                continue;
            }

            if (character is 'e' or 'E')
            {
                return NumberTextFault.ExponentNotAccepted;
            }

            if (character != '.')
            {
                return NumberTextFault.UnexpectedCharacter;
            }

            if (point >= 0)
            {
                return NumberTextFault.MoreThanOnePoint;
            }

            point = at;
        }

        return NumberTextFault.None;
    }

    // The digits of a whole part as the number they count. Only ever called with at most nineteen digits,
    // which is what a ulong holds.
    private static ulong MagnitudeOf(ReadOnlySpan<char> digits)
    {
        var magnitude = 0UL;
        foreach (var digit in digits)
        {
            magnitude = (magnitude * 10) + (ulong)(digit - '0');
        }

        return magnitude;
    }

    // The fraction's first 32 binary places, plus the place past them and whether anything is left past that:
    // the three things nearest-with-ties-to-even needs. The decimal fraction is doubled over and over, and
    // the carry out of each doubling is the next binary place, because doubling a proper fraction gives one
    // whole or none and a proper fraction again (University of Alaska Fairbanks, CS 301, "Conversion of
    // Fractions"). Every digit is read, so a tie is told from a hair past one however long the text is.
    private static uint BinaryPlacesOf(
        ReadOnlySpan<char> digits, out bool nextPlace, out bool anythingPastIt)
    {
        // A fraction of nine digits or fewer, which is every number a file is written with by hand, needs no
        // doubling at all: one division gives the same three answers, and it stays inside a ulong because
        // nine digits shifted 32 places is under 2^62. The two ways are held to the same values by the
        // round trip over 100,000 generated texts and by the folded constant (T1 and T2).
        if (digits.Length <= DigitsPerLimb)
        {
            return PlacesByDivision(digits, out nextPlace, out anythingPastIt);
        }

        var limbCount = (digits.Length + DigitsPerLimb - 1) / DigitsPerLimb;
        Span<uint> limbs = stackalloc uint[MostFractionLimbs];
        var fraction = limbs[..limbCount];
        FillLimbs(digits, fraction);

        var places = 0u;
        for (var place = 0; place < FractionPlaces; place++)
        {
            places = (places << 1) | Doubled(fraction);
        }

        nextPlace = Doubled(fraction) == 1;
        anythingPastIt = fraction.IndexOfAnyExcept(0u) >= 0;
        return places;
    }

    // The first 32 binary places of a fraction short enough to count as one number over a power of ten, and
    // the two things rounding needs after them: whether the next place is set, and whether anything is left
    // past it. What is left over after the 32 places, doubled, says both - it is the next place when it
    // reaches the denominator, and anything other than nothing or exactly the denominator leaves something
    // past that place.
    private static uint PlacesByDivision(
        ReadOnlySpan<char> digits, out bool nextPlace, out bool anythingPastIt)
    {
        var numerator = 0UL;
        var denominator = 1UL;
        foreach (var digit in digits)
        {
            numerator = (numerator * 10) + (ulong)(digit - '0');
            denominator *= 10;
        }

        var scaled = numerator << FractionPlaces;
        var places = scaled / denominator;
        var rest = (scaled - (places * denominator)) * 2;
        nextPlace = rest >= denominator;
        anythingPastIt = rest != 0 && rest != denominator;
        return (uint)places;
    }

    // The digits as limbs of nine, most significant first, the last limb padded with zeros on the right so
    // that every limb counts the same place value and doubling can carry between them.
    private static void FillLimbs(ReadOnlySpan<char> digits, Span<uint> limbs)
    {
        for (var limb = 0; limb < limbs.Length; limb++)
        {
            var value = 0u;
            for (var place = 0; place < DigitsPerLimb; place++)
            {
                var at = (limb * DigitsPerLimb) + place;
                value = (value * 10) + (at < digits.Length ? (uint)(digits[at] - '0') : 0u);
            }

            limbs[limb] = value;
        }
    }

    // One doubling of the fraction, carrying from the least significant limb up. What carries out of the
    // most significant limb is the next binary place of the fraction.
    private static uint Doubled(Span<uint> limbs)
    {
        var carry = 0u;
        for (var limb = limbs.Length - 1; limb >= 0; limb--)
        {
            var doubled = (limbs[limb] * 2) + carry;
            carry = doubled >= LimbScale ? 1u : 0u;
            limbs[limb] = doubled - (carry * LimbScale);
        }

        return carry;
    }

    private readonly ref struct DecimalParts
    {
        public DecimalParts(
            bool negative, ReadOnlySpan<char> whole, ReadOnlySpan<char> fraction, bool hasPoint)
        {
            Negative = negative;
            Whole = whole;
            Fraction = fraction;
            HasPoint = hasPoint;
        }

        public bool Negative { get; }

        public ReadOnlySpan<char> Whole { get; }

        public ReadOnlySpan<char> Fraction { get; }

        public bool HasPoint { get; }
    }
}
