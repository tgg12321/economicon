// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// The IEEE 754 values whose bits a store must keep as they lie: the two zeros, the two infinities, a quiet
/// NaN carrying a payload and the smallest subnormal value. Anything that normalises a decimal value as it is
/// written, hashed or restored turns one of these into another and is caught by it
/// (work/m2-tier-a-stores/goal.md, "Saved and hashed as they lie").
/// </summary>
internal static class SpecialDecimals
{
    /// <summary>A quiet NaN whose payload is not the one .NET's own <c>NaN</c> carries.</summary>
    internal const ulong NaNBits = 0x7FF8_0000_DEAD_BEEF;

    /// <summary>A quiet NaN differing from <see cref="NaNBits"/> in its payload alone.</summary>
    internal const ulong OtherNaNBits = 0x7FF8_0000_DEAD_BEEE;

    internal const uint NarrowNaNBits = 0x7FC0_BEEF;

    internal const uint OtherNarrowNaNBits = 0x7FC0_BEEE;

    internal static readonly double[] Binary64 =
    [
        0.0,
        -0.0,
        double.PositiveInfinity,
        double.NegativeInfinity,
        BitConverter.UInt64BitsToDouble(NaNBits),
        double.Epsilon,
    ];

    internal static readonly float[] Binary32 =
    [
        0f,
        -0f,
        float.PositiveInfinity,
        float.NegativeInfinity,
        BitConverter.UInt32BitsToSingle(NarrowNaNBits),
        float.Epsilon,
    ];

    /// <summary>How many special values there are, one per row or entity a test gives them.</summary>
    internal static int Count => Binary64.Length;
}
