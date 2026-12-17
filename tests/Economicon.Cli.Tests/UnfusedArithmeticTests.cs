// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A multiply and an add, rounded twice. Every function this milestone approximates is built from IEEE 754
/// multiply and add in source order, so a machine that collapsed a pair into one rounding (a fused
/// multiply-add) or that carried the product in a wider type would give different results from one that did
/// not. Each case is checked both ways: the source sequence must give the twice-rounded answer, and the
/// runtime's own fused operation must give the other one, which is what makes the case worth asking about
/// (progress.md, T1).
/// </summary>
public class UnfusedArithmeticTests
{
    private static IEnumerable<TestCaseData> DoubleCases() => Cases(UnfusedArithmetic.DoubleCases());

    private static IEnumerable<TestCaseData> SingleCases() => Cases(UnfusedArithmetic.SingleCases());

    [TestCaseSource(nameof(DoubleCases))]
    public void DoubleResultBits_OfACase_RoundsTheProductBeforeTheSum(UnfusedCase one)
    {
        var bits = UnfusedArithmetic.DoubleResultBits(one);

        Assert.That(bits, Is.EqualTo(one.Unfused), () => $"{bits:x16} for {one.Name}");
    }

    [TestCaseSource(nameof(SingleCases))]
    public void SingleResultBits_OfACase_RoundsTheProductBeforeTheSum(UnfusedCase one)
    {
        var bits = UnfusedArithmetic.SingleResultBits(one);

        Assert.That(bits, Is.EqualTo(one.Unfused), () => $"{bits:x16} for {one.Name}");
    }

    // Without this the case would prove nothing: operands one rounding takes to the same answer pass the two
    // tests above whatever the machine did with them.
    [TestCaseSource(nameof(DoubleCases))]
    public void FusedMultiplyAdd_OfADoubleCase_GivesAnAnswerTheSourceSequenceDoesNot(UnfusedCase one)
    {
        var fused = double.FusedMultiplyAdd(
            BitConverter.UInt64BitsToDouble(one.A),
            BitConverter.UInt64BitsToDouble(one.B),
            BitConverter.UInt64BitsToDouble(one.C));

        Assert.Multiple(() =>
        {
            Assert.That(BitConverter.DoubleToUInt64Bits(fused), Is.EqualTo(one.Fused), one.Name);
            Assert.That(one.Fused, Is.Not.EqualTo(one.Unfused), one.Name);
        });
    }

    [TestCaseSource(nameof(SingleCases))]
    public void FusedMultiplyAdd_OfASingleCase_GivesAnAnswerTheSourceSequenceDoesNot(UnfusedCase one)
    {
        var fused = float.FusedMultiplyAdd(
            BitConverter.UInt32BitsToSingle((uint)one.A),
            BitConverter.UInt32BitsToSingle((uint)one.B),
            BitConverter.UInt32BitsToSingle((uint)one.C));

        Assert.Multiple(() =>
        {
            Assert.That((ulong)BitConverter.SingleToUInt32Bits(fused), Is.EqualTo(one.Fused), one.Name);
            Assert.That(one.Fused, Is.Not.EqualTo(one.Unfused), one.Name);
        });
    }

    private static IEnumerable<TestCaseData> Cases(UnfusedCase[] cases) =>
        cases.Select(one => new TestCaseData(one).SetArgDisplayNames(one.Name));
}
