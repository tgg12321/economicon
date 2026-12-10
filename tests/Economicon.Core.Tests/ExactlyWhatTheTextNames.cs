// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace Economicon.Core.Tests;

/// <summary>
/// What a decimal text names, worked out a second way: the grammar as a pattern instead of as a scan, and the
/// value over <see cref="BigInteger"/> instead of over a fraction doubled place by place. It shares nothing
/// with how <see cref="NumberText"/> arrives at the same answer, so it is evidence about the answer and not a
/// restatement of the code that produced it.
/// </summary>
internal static partial class ExactlyWhatTheTextNames
{
    // Q32.32: 32 binary places to the fraction.
    private const int FractionPlaces = 32;

    /// <summary>
    /// Whether the text is a number at all: the grammar written as one pattern - an optional minus, a whole
    /// part that is a single zero or does not start with one, and an optional point with at least one digit
    /// after it - and no more digits than the limit allows.
    /// </summary>
    public static bool IsANumber(string text) =>
        ANumber().IsMatch(text) && text.Count(char.IsAsciiDigit) <= NumberText.MaxDigits;

    /// <summary>
    /// The <see cref="Fixed64"/> step nearest what the text names, an exact half to the even step, or
    /// <see langword="null"/> when no step is: the digits times 2^32 over ten to the places, as one division.
    /// </summary>
    public static long? NearestStep(string text)
    {
        var negative = text[0] == '-';
        var body = negative ? text[1..] : text;
        var point = body.IndexOf('.', StringComparison.Ordinal);
        var whole = point < 0 ? body : body[..point];
        var places = point < 0 ? string.Empty : body[(point + 1)..];

        var scale = BigInteger.Pow(10, places.Length);
        var digits = (BigInteger.Parse(whole, CultureInfo.InvariantCulture) * scale)
            + (places.Length == 0 ? BigInteger.Zero : BigInteger.Parse(places, CultureInfo.InvariantCulture));
        var steps = BigInteger.DivRem(digits << FractionPlaces, scale, out var rest);
        if ((rest * 2) > scale || ((rest * 2) == scale && !steps.IsEven))
        {
            steps += BigInteger.One;
        }

        var signed = negative ? -steps : steps;
        return signed >= long.MinValue && signed <= long.MaxValue ? (long)signed : null;
    }

    /// <summary>
    /// The whole number the text names, or <see langword="null"/> when it names none: a whole-number field
    /// takes no point at all, and a count outside a <see cref="long"/> is no count.
    /// </summary>
    public static long? WholeNumber(string text)
    {
        if (text.Contains('.', StringComparison.Ordinal))
        {
            return null;
        }

        var value = BigInteger.Parse(text, CultureInfo.InvariantCulture);
        return value >= long.MinValue && value <= long.MaxValue ? (long)value : null;
    }

    // No capture and a timeout, as every regex in this repo has: the texts are untrusted, and this pattern
    // is read for its own sake and never for the groups in it.
    [GeneratedRegex(
        @"^-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex ANumber();
}
