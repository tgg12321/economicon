// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// Which NaN arithmetic produces, and which NaN this engine writes. IEEE 754 leaves a NaN's sign and payload
/// to the machine, and x64 and ARM64 are known to differ, so a function that passed a NaN through from its own
/// arithmetic would give different bits on different machines. These tests pin the two halves of the answer:
/// the shape every platform's arithmetic NaN has, and the single pattern the constant carries everywhere,
/// which is the one the transcendental functions return (progress.md, T1).
/// </summary>
public class ArithmeticNaNTests
{
    // The exponent of a NaN or an infinity, and the mantissa bit that makes it quiet rather than signalling.
    private const ulong DoubleExponent = 0x7FF0000000000000;
    private const ulong DoubleQuietBit = 0x0008000000000000;
    private const ulong DoublePayload = 0x0007FFFFFFFFFFFF;
    private const uint SingleExponent = 0x7F800000;
    private const uint SingleQuietBit = 0x00400000;
    private const uint SinglePayload = 0x003FFFFF;

    // Read, not folded: a constant the compiler can see would be folded under its own rules and say nothing
    // about what this machine's divide, subtract, multiply and square root produce.
    private static readonly double[] ADouble = [0.0, double.PositiveInfinity, -1.0];
    private static readonly float[] ASingle = [0.0f, float.PositiveInfinity, -1.0f];

    private static ulong[] DoubleNaNs() =>
    [
        Bits(Divide(ADouble[0], ADouble[0])),
        Bits(Subtract(ADouble[1], ADouble[1])),
        Bits(Multiply(ADouble[0], ADouble[1])),
        Bits(double.Sqrt(ADouble[2])),
    ];

    private static uint[] SingleNaNs() =>
    [
        Bits(Divide(ASingle[0], ASingle[0])),
        Bits(Subtract(ASingle[1], ASingle[1])),
        Bits(Multiply(ASingle[0], ASingle[1])),
        Bits(float.Sqrt(ASingle[2])),
    ];

    // The sign is the one bit the machines are allowed to differ in, so a function that returned its own
    // arithmetic's NaN would return different bits on x64 and on ARM64. The payload has to be empty too: a
    // machine that put the operands in it would differ in 51 more bits.
    [Test]
    public void ArithmeticNaN_FromEveryOperationThatMakesOne_IsQuietWithNoPayload()
    {
        Assert.Multiple(() =>
        {
            foreach (var bits in DoubleNaNs())
            {
                Assert.That(bits & DoubleExponent, Is.EqualTo(DoubleExponent), () => $"{bits:x16}");
                Assert.That(bits & DoubleQuietBit, Is.EqualTo(DoubleQuietBit), () => $"{bits:x16}");
                Assert.That(bits & DoublePayload, Is.Zero, () => $"{bits:x16}");
            }

            foreach (var bits in SingleNaNs())
            {
                Assert.That(bits & SingleExponent, Is.EqualTo(SingleExponent), () => $"{bits:x8}");
                Assert.That(bits & SingleQuietBit, Is.EqualTo(SingleQuietBit), () => $"{bits:x8}");
                Assert.That(bits & SinglePayload, Is.Zero, () => $"{bits:x8}");
            }
        });
    }

    // One NaN per machine, not one per operation: so a function only has to replace it once, wherever it came
    // from, rather than reason about which operation produced the NaN it is holding.
    [Test]
    public void ArithmeticNaN_FromEveryOperationThatMakesOne_HasTheSameBits()
    {
        Assert.Multiple(() =>
        {
            Assert.That(DoubleNaNs(), Is.All.EqualTo(DoubleNaNs()[0]));
            Assert.That(SingleNaNs(), Is.All.EqualTo(SingleNaNs()[0]));
        });
    }

    // The pattern the functions return, and the reason they can: the constant is written into the assembly, so
    // it is the same bits on every machine and in every build, unlike the arithmetic NaN above.
    [Test]
    public void NaNConstant_IsTheOnePatternEveryMachineWrites()
    {
        Assert.Multiple(() =>
        {
            Assert.That(BitConverter.DoubleToUInt64Bits(double.NaN), Is.EqualTo(0xFFF8000000000000));
            Assert.That(BitConverter.SingleToUInt32Bits(float.NaN), Is.EqualTo(0xFFC00000));
        });
    }

    private static ulong Bits(double value) => BitConverter.DoubleToUInt64Bits(value);

    private static uint Bits(float value) => BitConverter.SingleToUInt32Bits(value);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static double Divide(double a, double b) => a / b;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static double Subtract(double a, double b) => a - b;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static double Multiply(double a, double b) => a * b;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float Divide(float a, float b) => a / b;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float Subtract(float a, float b) => a - b;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float Multiply(float a, float b) => a * b;
}
