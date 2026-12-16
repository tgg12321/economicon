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

    /// <summary>The bits of <see cref="Binary64"/> in order, little-endian, as a store writes them.</summary>
    internal const string Binary64Hex =
        "0000000000000000"
        + "0000000000000080"
        + "000000000000F07F"
        + "000000000000F0FF"
        + "EFBEADDE0000F87F"
        + "0100000000000000";

    /// <summary>The bits of <see cref="Binary32"/> in order, little-endian, as a store writes them.</summary>
    internal const string Binary32Hex =
        "00000000"
        + "00000080"
        + "0000807F"
        + "000080FF"
        + "EFBEC07F"
        + "01000000";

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

    /// <summary>Which of the values is the NaN, for a test that changes its payload alone.</summary>
    internal static int NaNAt => 4;

    /// <summary>
    /// The bits of the values, which is what tests compare: as numbers the two zeros are equal and a NaN is
    /// equal to nothing at all, so comparing values would pass whatever normalisation did to them.
    /// </summary>
    internal static ulong[] BitsOf(IEnumerable<double> values) =>
        [.. values.Select(BitConverter.DoubleToUInt64Bits)];

    internal static uint[] BitsOf(IEnumerable<float> values) =>
        [.. values.Select(BitConverter.SingleToUInt32Bits)];
}
