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
internal static class NumberRows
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

    private static Fixed64 Raw(long raw) => Fixed64.FromRaw(raw);

    private static string Bits(Fixed64 value) => TrailRow.Hex((ulong)value.Raw);

    private static string Sign(int comparison) => comparison.ToString(CultureInfo.InvariantCulture);

    private static string Flag(bool value) => value ? "1" : "0";
}
