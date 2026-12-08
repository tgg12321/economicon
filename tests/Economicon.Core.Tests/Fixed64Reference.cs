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
    /// What an operation whose exact result in raw steps is <paramref name="exact"/> must do: hold that result,
    /// or throw naming <paramref name="operation"/>. An <see cref="Int128"/> holds every sum, difference and
    /// negation of two <see cref="long"/>s exactly, so it answers both which result is right and whether there
    /// is one at all.
    /// </summary>
    public static IResolveConstraint TheResultOf(Int128 exact, string operation) =>
        exact >= long.MinValue && exact <= long.MaxValue
            ? Is.EqualTo((long)exact)
            : Throws.TypeOf<OverflowException>().With.Message.StartsWith($"Fixed64 {operation} overflowed");
}
