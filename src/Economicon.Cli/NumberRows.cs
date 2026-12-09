// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The rows of the trail's number sections: every <see cref="Fixed64"/> operation and every
/// <see cref="DMath"/> function the fingerprint tests fold, each written over the trail's fixed inputs. A
/// value goes in as its raw bits in hex, a comparison as -1, 0 or 1, a flag as 0 or 1, and a
/// <see cref="Fixed64"/>'s text as its own invariant decimal: nothing a double could have written
/// (goal.md, *Done when*, **Content**).
/// </summary>
public static class NumberRows
{
    /// <summary>
    /// Every operation <c>Fixed64FingerprintTests</c> folds except "to double", which gives a double and so
    /// has no place in a trail two machines compare.
    /// </summary>
    public static TrailRow[] Fixed64Operations() =>
    [
        new("add", 2, (left, right, _) => Bits(Raw(left) + Raw(right))),
        new("subtract", 2, (left, right, _) => Bits(Raw(left) - Raw(right))),
        new("negate", 1, (left, _, _) => Bits(-Raw(left))),
        new("multiply", 2, (left, right, _) => Bits(Raw(left) * Raw(right))),
        new("divide", 2, (left, right, _) => Bits(Raw(left) / Raw(right))),
        new("from-long", 1, (left, _, _) => Bits((Fixed64)left)),
        new("from-int", 1, (left, _, _) => Bits((Fixed64)(int)left)),
        new("compare", 2, (left, right, _) => Sign(Raw(left).CompareTo(Raw(right)))),
        new("equals", 2, (left, right, _) => Flag(Raw(left).Equals(Raw(right)))),
        new("equal", 2, (left, right, _) => Flag(Raw(left) == Raw(right))),
        new("not-equal", 2, (left, right, _) => Flag(Raw(left) != Raw(right))),
        new("less", 2, (left, right, _) => Flag(Raw(left) < Raw(right))),
        new("less-or-equal", 2, (left, right, _) => Flag(Raw(left) <= Raw(right))),
        new("greater", 2, (left, right, _) => Flag(Raw(left) > Raw(right))),
        new("greater-or-equal", 2, (left, right, _) => Flag(Raw(left) >= Raw(right))),

        // The one way a value leaves for a person to read that a trail may hold: its decimal text, which
        // every machine has to agree on character for character.
        new("text", 1, (left, _, _) => Raw(left).ToString()),
    ];

    /// <summary>
    /// Every function <c>Fixed64FingerprintTests</c> folds. The five that take both a long and a
    /// <see cref="Fixed64"/> keep a row each: an overload that started picking the other argument would move
    /// one row and leave the other where it was.
    /// </summary>
    public static TrailRow[] DMathFunctions() =>
    [
        new("abs-long", 1, (value, _, _) => Bits(DMath.Abs(value))),
        new("abs-fixed64", 1, (value, _, _) => Bits(DMath.Abs(Raw(value)))),
        new("sign-long", 1, (value, _, _) => Sign(DMath.Sign(value))),
        new("sign-fixed64", 1, (value, _, _) => Sign(DMath.Sign(Raw(value)))),
        new("min-long", 2, (left, right, _) => Bits(DMath.Min(left, right))),
        new("min-fixed64", 2, (left, right, _) => Bits(DMath.Min(Raw(left), Raw(right)))),
        new("max-long", 2, (left, right, _) => Bits(DMath.Max(left, right))),
        new("max-fixed64", 2, (left, right, _) => Bits(DMath.Max(Raw(left), Raw(right)))),
        new("clamp-long", 3, (value, minimum, maximum) => Bits(DMath.Clamp(value, minimum, maximum))),
        new(
            "clamp-fixed64",
            3,
            (value, minimum, maximum) => Bits(DMath.Clamp(Raw(value), Raw(minimum), Raw(maximum)))),

        // The four ways out to a whole number, which have one row each: they take a Fixed64 and give a long,
        // so there is no second overload to disagree with.
        new("floor", 1, (value, _, _) => Bits(DMath.Floor(Raw(value)))),
        new("ceiling", 1, (value, _, _) => Bits(DMath.Ceiling(Raw(value)))),
        new("round", 1, (value, _, _) => Bits(DMath.Round(Raw(value)))),
        new("truncate", 1, (value, _, _) => Bits(DMath.Truncate(Raw(value)))),

        // The helpers for counts and money, over the inputs read as longs of units rather than as step
        // counts.
        new("add-long", 2, (left, right, _) => Bits(DMath.Add(left, right))),
        new("subtract-long", 2, (left, right, _) => Bits(DMath.Subtract(left, right))),
        new("multiply-long", 2, (left, right, _) => Bits(DMath.Multiply(left, right))),
        new("scale", 2, (amount, rate, _) => Bits(DMath.Scale(amount, Raw(rate)))),

        // The approximated functions. Three of them refuse part of their range and Pow reaches all four
        // outcomes, so these rows are where most of the trail's failure words come from.
        new("sqrt", 1, (value, _, _) => Bits(DMath.Sqrt(Raw(value)))),
        new("exp", 1, (value, _, _) => Bits(DMath.Exp(Raw(value)))),
        new("log", 1, (value, _, _) => Bits(DMath.Log(Raw(value)))),
        new("pow", 2, (value, exponent, _) => Bits(DMath.Pow(Raw(value), Raw(exponent)))),
    ];

    private static Fixed64 Raw(long raw) => Fixed64.FromRaw(raw);

    private static string Bits(Fixed64 value) => TrailRow.Hex((ulong)value.Raw);

    private static string Bits(long value) => TrailRow.Hex((ulong)value);

    private static string Sign(int comparison) => comparison.ToString(CultureInfo.InvariantCulture);

    private static string Flag(bool value) => value ? "1" : "0";
}
