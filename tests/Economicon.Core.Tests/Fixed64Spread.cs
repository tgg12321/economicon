// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The raw values every exact <see cref="Fixed64"/> operation is checked over: both ends of the range and one
/// step inside each, the steps around zero and around one in both signs, and two values with bits spread
/// through the whole word.
/// </summary>
internal static class Fixed64Spread
{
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
}
