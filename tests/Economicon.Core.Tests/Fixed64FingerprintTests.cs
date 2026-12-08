// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The same-bits check: every <see cref="Fixed64"/> operation run over one fixed set of a million generated
/// inputs, the outcome of each input folded into one 64-bit fingerprint, and that fingerprint compared with a
/// constant. CI runs this on Windows x64, Linux x64 and macOS ARM64, so a result that differs by one step on
/// one machine turns the row for that operation red on that machine alone.
/// </summary>
[Category("Slow")]
public class Fixed64FingerprintTests
{
    private const int InputCount = 1_000_000;

    // 2^32 steps to the whole number, restated here rather than read from Fixed64 so the inputs are fixed by
    // the test and not by the type under test. The shapes below need it to put a value near one.
    private const long RawOne = 1L << 32;

    // FNV-1a's 64-bit offset basis and prime.
    private const ulong OffsetBasis = 14695981039346656037UL;

    private const ulong Prime = 1099511628211UL;

    // Both ends of the range and one step inside each, zero and a step either side, a half in both signs, one
    // and a step either side in both signs, and 2^30 as a whole number. The generator draws from these so the
    // corners every operation gets wrong appear in the set rather than being left to chance.
    private static readonly long[] Edges =
    [
        long.MinValue,
        long.MinValue + 1,
        long.MaxValue,
        long.MaxValue - 1,
        0,
        1,
        -1,
        1L << 31,
        -(1L << 31),
        RawOne,
        -RawOne,
        RawOne + 1,
        RawOne - 1,
        -(RawOne + 1),
        -(RawOne - 1),
        1L << 62,
    ];

    // Generated once for the whole fixture: every operation must see exactly the same set, and 16 MB of pairs
    // costs less than generating them again for each row.
    private static readonly (long Left, long Right)[] Pairs = GeneratePairs();

    private static IEnumerable<TestCaseData> Operations()
    {
        yield return Operation("add", 0x8FBF_A2D5_42CF_CC60, (left, right) => Bits(Raw(left) + Raw(right)));
        yield return Operation("subtract", 0x5E1A_6B38_E855_F5D2, (left, right) => Bits(Raw(left) - Raw(right)));
        yield return Operation("negate", 0x3814_04C7_A60F_E8DD, (left, _) => Bits(-Raw(left)));
        yield return Operation("multiply", 0x8FDA_FD15_3C59_C57C, (left, right) => Bits(Raw(left) * Raw(right)));
        yield return Operation("divide", 0xC4B2_A891_444E_7458, (left, right) => Bits(Raw(left) / Raw(right)));
        yield return Operation("from long", 0x2A0F_6E98_5B00_22D5, (left, _) => Bits((Fixed64)left));
        yield return Operation("from int", 0x98E0_F7E3_8045_3D25, (left, _) => Bits((Fixed64)(int)left));
        yield return Operation("compare", 0x6708_9993_C3A3_E285, (left, right) => Sign(Raw(left).CompareTo(Raw(right))));
        yield return Operation("equals", 0x741F_4FC1_6681_47A5, (left, right) => Flag(Raw(left).Equals(Raw(right))));
        yield return Operation("equal", 0x741F_4FC1_6681_47A5, (left, right) => Flag(Raw(left) == Raw(right)));
        yield return Operation("not equal", 0x744E_4267_A2E5_8605, (left, right) => Flag(Raw(left) != Raw(right)));
        yield return Operation("less", 0xA6BF_DCB3_FD1A_BDAD, (left, right) => Flag(Raw(left) < Raw(right)));
        yield return Operation("less or equal", 0xAFDD_5FD1_D37E_D07D, (left, right) => Flag(Raw(left) <= Raw(right)));
        yield return Operation("greater", 0xAA93_968E_4079_630D, (left, right) => Flag(Raw(left) > Raw(right)));
        yield return Operation("greater or equal", 0x9E62_49ED_7ED8_573D, (left, right) => Flag(Raw(left) >= Raw(right)));
    }

    [TestCaseSource(nameof(Operations))]
    public void Operation_OverAMillionGeneratedInputs_FoldsToItsRecordedFingerprint(
        string operation, ulong expected, Func<long, long, ulong> run)
    {
        var fingerprint = FingerprintOf(run);

        Assert.That(
            fingerprint,
            Is.EqualTo(expected),
            FormattableString.Invariant($"Fixed64 {operation} folded to 0x{fingerprint:X16}"));
    }

    // Without this the rows above could all pass over a set that had quietly collapsed - every input zero,
    // say - and say nothing about any machine. It checks the set is the one the goal asks for: the edges,
    // values around zero and around one, and every magnitude in between.
    [Test]
    public void GeneratedInputs_AreTheSpreadTheFingerprintsAreTakenOver()
    {
        Assert.Multiple(() =>
        {
            Assert.That(EdgesMissingFromTheInputs(), Is.Empty, "edges never generated");

            // Measured over this set, 574,400 pairs have a half around zero and 568,868 one around one (the
            // shape that aims there, plus what the edge table and the log-uniform tail contribute). The floor
            // is far under those and far over an accident: a generator edit that left a shape reachable by a
            // handful of inputs is as wrong as one that lost it.
            Assert.That(
                CountOfMagnitudesWhere(magnitude => magnitude is > 0 and < 0x1_FFFF),
                Is.GreaterThan(100_000),
                "around zero");
            Assert.That(
                CountOfMagnitudesWhere(magnitude => magnitude is >= RawOne - 0x8000 and <= RawOne + 0x8000),
                Is.GreaterThan(100_000),
                "around one");
            Assert.That(MagnitudeExponentsReached(), Is.EqualTo(ulong.MaxValue), "a bit per power of two reached");
        });
    }

    // The two operations with a failure path each: proof that the fingerprints above fold real overflows and
    // a real divide by zero, and not only values that happened to fit.
    [Test]
    public void GeneratedInputs_ForMultiplyAndDivide_ReachAResultAnOverflowAndADivideByZero()
    {
        Assert.Multiple(() =>
        {
            Assert.That(OutcomeKindsReached((left, right) => Bits(Raw(left) * Raw(right))), Is.EqualTo(new ulong[] { 0, 1 }));
            Assert.That(OutcomeKindsReached((left, right) => Bits(Raw(left) / Raw(right))), Is.EqualTo(new ulong[] { 0, 1, 2 }));
        });
    }

    private static TestCaseData Operation(string name, ulong expected, Func<long, long, ulong> run) =>
        new TestCaseData(name, expected, run).SetArgDisplayNames(name);

    private static long[] EdgesMissingFromTheInputs() =>
        Edges.Where(edge => !Pairs.Any(pair => pair.Left == edge || pair.Right == edge)).ToArray();

    private static int CountOfMagnitudesWhere(Func<ulong, bool> holds) =>
        Pairs.Count(pair => holds(Magnitude(pair.Left)) || holds(Magnitude(pair.Right)));

    // The lowest value's distance from zero is 2⁶³, which no long holds, so it is taken unsigned: negating it
    // wraps to the bit pattern that reads as 2⁶³.
    private static ulong Magnitude(long raw) => (ulong)(raw < 0 ? unchecked(-raw) : raw);

    /// <summary>
    /// A bit per power of two that some input's distance from zero falls on, bit 0 for a single step and bit
    /// 63 for the lowest value. All 64 set is what "a spread over the whole range" means here.
    /// </summary>
    private static ulong MagnitudeExponentsReached()
    {
        var reached = 0UL;
        foreach (var (left, right) in Pairs)
        {
            reached |= ExponentBit(left) | ExponentBit(right);
        }

        return reached;
    }

    private static ulong ExponentBit(long raw)
    {
        var magnitude = Magnitude(raw);

        return magnitude == 0 ? 0 : 1UL << (63 - BitOperations.LeadingZeroCount(magnitude));
    }

    private static ulong[] OutcomeKindsReached(Func<long, long, ulong> run) =>
        Pairs.Select(pair => Outcome(run, pair.Left, pair.Right).Kind).Distinct().Order().ToArray();

    private static Fixed64 Raw(long raw) => Fixed64.FromRaw(raw);

    private static ulong Bits(Fixed64 value) => (ulong)value.Raw;

    private static ulong Flag(bool value) => value ? 1UL : 0UL;

    private static ulong Sign(int comparison) => (ulong)(long)comparison;

    /// <summary>
    /// The fingerprint of <paramref name="run"/> over the whole input set: two words folded per input, the
    /// kind of outcome and its bits, so a result that happens to equal a marker cannot pass for a throw.
    /// </summary>
    private static ulong FingerprintOf(Func<long, long, ulong> run)
    {
        var fingerprint = OffsetBasis;
        foreach (var (left, right) in Pairs)
        {
            var (kind, bits) = Outcome(run, left, right);
            fingerprint = Fold(Fold(fingerprint, kind), bits);
        }

        return fingerprint;
    }

    // FNV-1a's step, taken a 64-bit word at a time rather than a byte at a time. An xor and a multiply by an
    // odd number are both reversible, so two runs that differ in one word can never fold to the same
    // fingerprint, however many words follow.
    private static ulong Fold(ulong fingerprint, ulong word) => (fingerprint ^ word) * Prime;

    // What one input did: a value, or the failure it raised. The failures are part of the contract every
    // machine has to agree on, so which exception came out is folded in as well.
    private static (ulong Kind, ulong Bits) Outcome(Func<long, long, ulong> run, long left, long right)
    {
        try
        {
            return (0, run(left, right));
        }
        catch (OverflowException)
        {
            return (1, 0);
        }
        catch (DivideByZeroException)
        {
            return (2, 0);
        }
    }

    private static (long Left, long Right)[] GeneratePairs()
    {
        var pairs = new (long, long)[InputCount];
        for (var index = 0; index < pairs.Length; index++)
        {
            // Four words an input: a shape and its payload for each side. Drawing them from separate words
            // keeps the shape from deciding anything about the value it shapes.
            var counter = (ulong)index * 4;
            pairs[index] = (
                Shaped(Mixed(counter), Mixed(counter + 1)),
                Shaped(Mixed(counter + 2), Mixed(counter + 3)));
        }

        return pairs;
    }

    /// <summary>
    /// One raw value, in the shape <paramref name="shape"/> asks for and from the bits of
    /// <paramref name="payload"/>: an edge, a value around zero, a value around one, or any magnitude at all.
    /// Every shape but the edges yields a distance from zero and takes its sign from one bit, so the set
    /// covers both signs of each shape evenly.
    /// </summary>
    private static long Shaped(ulong shape, ulong payload)
    {
        if ((shape & 3) == 0)
        {
            return Edges[(shape >> 9) & 15];
        }

        var magnitude = (shape & 3) switch
        {
            // A fraction below 2⁻¹⁵: the values around zero, where the last steps are all there is.
            1 => payload & 0x1_FFFF,
            // Within 2⁻¹⁷ of one, where a rate or a ratio usually sits.
            2 => (RawOne - 0x8000) + (payload & 0xFFFF),
            // Every magnitude the range holds, from one step to the highest value: the payload shifted down
            // by a shift the shape picks, so each power of two gets about as many values as every other.
            _ => (payload >> (int)((shape >> 2) & 63)) & long.MaxValue,
        };

        return (shape & 0x100) != 0 ? -(long)magnitude : (long)magnitude;
    }

    /// <summary>
    /// SplitMix64's mixing rounds over the golden-ratio stride times <paramref name="counter"/>. Integer
    /// multiply, xor and shift only, so the word is the same on every machine; and it is a function of the
    /// counter alone, so no state is carried between inputs and any one input can be reproduced without
    /// replaying the ones before it. <see cref="System.Random"/> is not an option - its sequence is not
    /// promised to stay the same between runtimes.
    /// </summary>
    /// <remarks>
    /// For every counter above zero this is the counter-th word the reference generator emits from a zero
    /// seed. At zero it is the mixer's one fixed point, zero, which is not a word of that stream, so the
    /// sequence here is the stream with a zero word in front. That costs one word of the four million: the
    /// first shape word of input 0, which then picks the first edge.
    /// </remarks>
    private static ulong Mixed(ulong counter)
    {
        // Vigna's reference splitmix64.c (https://prng.di.unimi.it/splitmix64.c), a fixed-increment version
        // of Java 8's SplittableRandom: its state advances by the stride a call, so the counter-th call sees
        // the stride times the counter.
        var word = counter * 0x9E37_79B9_7F4A_7C15UL;
        word = (word ^ (word >> 30)) * 0xBF58_476D_1CE4_E5B9UL;
        word = (word ^ (word >> 27)) * 0x94D0_49BB_1331_11EBUL;

        return word ^ (word >> 31);
    }
}
