// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// One multiply and one add, each rounded on its own, over operands chosen so that a machine which rounded
/// them together instead would give a different answer. Every transcendental function of this milestone is
/// built from IEEE 754 multiply and add in source order, so that one rounding per operation is the ground the
/// rest of the arithmetic stands on: these cases are what proves the ground on each platform and on the build
/// games ship as, and they are the engine trail's first section for that reason (progress.md, T1).
/// </summary>
public static class UnfusedArithmetic
{
    public const string SectionName = EngineTrail.Name + ":unfused";

    private const string DoubleOperation = "multiply-add-double";
    private const string SingleOperation = "multiply-add-single";

    /// <summary>
    /// 1 + 2^-52 squared, against an addend that cancels all of it the product keeps and none of the bits the
    /// product dropped: two roundings give exactly zero, one rounding gives the 2^-104 the product dropped.
    /// </summary>
    private static readonly UnfusedCase DoubleCancels = new(
        "double, a product whose dropped bits survive one rounding",
        A: 0x3FF0000000000001, B: 0x3FF0000000000001, C: 0xBFF0000000000002,
        Unfused: 0x0000000000000000, Fused: 0x3970000000000000);

    /// <summary>
    /// The same square against 2^-53: two roundings land on a tie and take the even neighbour, while the bits
    /// one rounding keeps break the tie upwards. One place in the last bit, the error this milestone is
    /// measured in.
    /// </summary>
    private static readonly UnfusedCase DoubleMovesTheLastBit = new(
        "double, a tie the dropped bits break the other way",
        A: 0x3FF0000000000001, B: 0x3FF0000000000001, C: 0x3CA0000000000000,
        Unfused: 0x3FF0000000000002, Fused: 0x3FF0000000000003);

    /// <summary>
    /// The <c>float</c> twin of <see cref="DoubleCancels"/>. It also catches a product left in a wider type:
    /// keeping 1 + 2^-23 squared as a <c>double</c> over the add leaves the same 2^-46 standing.
    /// </summary>
    private static readonly UnfusedCase SingleCancels = new(
        "float, a product whose dropped bits survive one rounding or a wider type",
        A: 0x3F800001, B: 0x3F800001, C: 0xBF800002,
        Unfused: 0x00000000, Fused: 0x28800000);

    /// <summary>The <c>float</c> twin of <see cref="DoubleMovesTheLastBit"/>.</summary>
    private static readonly UnfusedCase SingleMovesTheLastBit = new(
        "float, a tie the dropped bits break the other way",
        A: 0x3F800001, B: 0x3F800001, C: 0x33800000,
        Unfused: 0x3F800002, Fused: 0x3F800003);

    private static readonly UnfusedCase[] TheDoubleCases = [DoubleCancels, DoubleMovesTheLastBit];

    private static readonly UnfusedCase[] TheSingleCases = [SingleCancels, SingleMovesTheLastBit];

    public static UnfusedCase[] DoubleCases() => [.. TheDoubleCases];

    public static UnfusedCase[] SingleCases() => [.. TheSingleCases];

    /// <summary>
    /// Writes every case as its own line, so a platform that disagrees about plain arithmetic is named here
    /// rather than in the sections built on top of it. A <c>float</c> case carries its 32 bits in the low half
    /// of the 16-digit field every trail value uses.
    /// </summary>
    public static void WriteTo(HashTrail trail)
    {
        ArgumentNullException.ThrowIfNull(trail);

        foreach (var one in TheDoubleCases)
        {
            Write(trail, DoubleOperation, one, DoubleResultBits(one));
        }

        foreach (var one in TheSingleCases)
        {
            Write(trail, SingleOperation, one, SingleResultBits(one));
        }
    }

    /// <summary>
    /// The bits of <c>(a * b) + c</c> as a <c>double</c>, the product rounded before the sum.
    /// </summary>
    public static ulong DoubleResultBits(UnfusedCase one) => BitConverter.DoubleToUInt64Bits(MultiplyThenAdd(
        BitConverter.UInt64BitsToDouble(one.A),
        BitConverter.UInt64BitsToDouble(one.B),
        BitConverter.UInt64BitsToDouble(one.C)));

    /// <summary>The bits of <c>(a * b) + c</c> as a <c>float</c>, in the low 32 of the result.</summary>
    public static ulong SingleResultBits(UnfusedCase one) => BitConverter.SingleToUInt32Bits(MultiplyThenAdd(
        BitConverter.UInt32BitsToSingle((uint)one.A),
        BitConverter.UInt32BitsToSingle((uint)one.B),
        BitConverter.UInt32BitsToSingle((uint)one.C)));

    // Not inlined, so the three operands reach the arithmetic as values the compiler knows nothing about and
    // it must emit the multiply and the add. Inlined, a compiler free to fold the whole call would fold it
    // under its own correct two-rounding rules and the case would pass without the machine having run it.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static double MultiplyThenAdd(double a, double b, double c) => (a * b) + c;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float MultiplyThenAdd(float a, float b, float c) => (a * b) + c;

    private static void Write(HashTrail trail, string operation, UnfusedCase one, ulong result) => trail.Line(
        operation, TrailRow.Hex(one.A), TrailRow.Hex(one.B), TrailRow.Hex(one.C), "ok", TrailRow.Hex(result));
}
