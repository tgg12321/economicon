// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// What <see cref="DMath"/>'s approximated functions are worth, measured against
/// <see cref="AccuracyReference"/> over the whole range each accepts: 100,000 generated inputs with the edges
/// among them, and the error of every one reported in units of <see cref="Fixed64"/>'s last place. These run
/// in the slow tier because the reference alone is microseconds an input
/// (work/m1-fixed-math/questions.md, A20).
/// </summary>
[Category("Slow")]
public class DMathAccuracyTests
{
    private const int InputCount = 100_000;

    // 2^32 steps to the whole number, restated here rather than read from Fixed64 so the inputs are fixed by
    // the test and not by the type under test.
    private const long RawOne = 1L << 32;

    // Both ends of what Sqrt accepts and the corners around them: zero, the first steps, the values around
    // one where a rate or a ratio sits, the largest even power of two and the top of the range. The generator
    // draws from these as well, so the corners appear in the set rather than being left to chance.
    private static readonly long[] Edges =
    [
        0,
        1,
        2,
        3,
        RawOne - 1,
        RawOne,
        RawOne + 1,
        1L << 31,
        1L << 62,
        (1L << 62) - 1,
        long.MaxValue - 1,
        long.MaxValue,
    ];

    // Generated once for the fixture: every function is measured over the same set, and the functions T12 to
    // T14 add narrow it to the range each of them accepts rather than drawing their own.
    private static readonly long[] Inputs = Generate();

    /// <summary>
    /// goal.md asks <see cref="DMath.Sqrt"/> to be correctly rounded, which is an error of no units of the
    /// last place at all - not a bound, but the nearest value every time.
    /// </summary>
    [Test]
    public void Sqrt_OverTheWholeAcceptedRange_IsTheNearestValueToTheTrueRoot()
    {
        var (worst, raw) = WorstError(DMath.Sqrt, AccuracyReference.Sqrt);

        Assert.That(
            worst,
            Is.EqualTo((Int128)0),
            FormattableString.Invariant($"worst error {worst} units of the last place, at raw {raw}"));
    }

    // Without this the measurement above could pass over a set that had quietly collapsed - every input zero,
    // say - and say nothing about the function's range. It checks the set is the spread it claims to be.
    [Test]
    public void GeneratedInputs_AreTheSpreadTheFunctionsAreMeasuredOver()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Edges.Where(edge => !Inputs.Contains(edge)), Is.Empty, "edges never generated");

            // Measured over this set: 38,239 inputs fall in the last steps above zero and 31,215 around one
            // (the shape that aims there, plus what the edges and the log-uniform tail contribute). The floor
            // is far under those and far over an accident, as the fingerprint test's are.
            Assert.That(
                Inputs.Count(raw => raw is > 0 and < 0x1_FFFF), Is.GreaterThan(10_000), "around zero");
            Assert.That(
                Inputs.Count(raw => raw >= RawOne - 0x8000 && raw <= RawOne + 0x8000),
                Is.GreaterThan(10_000),
                "around one");

            // A bit per power of two some input falls on, bit 0 for a single step and bit 62 for the top of
            // the range. Sqrt accepts no negative value, so 63 of the 64 are what a full spread means here.
            Assert.That(MagnitudeExponentsReached(), Is.EqualTo((1UL << 63) - 1), "a bit per power of two");
        });
    }

    /// <summary>
    /// The largest error <paramref name="function"/> makes against <paramref name="reference"/> over the
    /// input set, and the raw value it was made on. Signed, so a function that leans one way can be read as
    /// leaning rather than only as wrong.
    /// </summary>
    private static (Int128 Worst, long Raw) WorstError(
        Func<Fixed64, Fixed64> function, Func<Fixed64, BigInteger> reference)
    {
        Int128 worst = 0;
        long worstRaw = 0;
        foreach (var raw in Inputs)
        {
            var value = Fixed64.FromRaw(raw);
            var error = AccuracyReference.ErrorInUlps(function(value), reference(value));
            if (Int128.Abs(error) > Int128.Abs(worst))
            {
                (worst, worstRaw) = (error, raw);
            }
        }

        return (worst, worstRaw);
    }

    private static ulong MagnitudeExponentsReached()
    {
        var reached = 0UL;
        foreach (var raw in Inputs)
        {
            reached |= raw == 0 ? 0 : 1UL << (63 - BitOperations.LeadingZeroCount((ulong)raw));
        }

        return reached;
    }

    /// <summary>
    /// The input set: an edge, a value in the last steps above zero, a value around one, or any magnitude the
    /// range holds, drawn from SplitMix64's mixing rounds over a counter as T5's fingerprint inputs are. The
    /// stream is a function of the counter alone, so any one input can be reproduced without replaying the
    /// ones before it.
    /// </summary>
    private static long[] Generate()
    {
        var inputs = new long[InputCount];
        for (var index = 0; index < inputs.Length; index++)
        {
            // Two words an input: a shape and its payload. Drawing them from separate words keeps the shape
            // from deciding anything about the value it shapes.
            var shape = Mixed((ulong)index * 2);
            var payload = Mixed(((ulong)index * 2) + 1);
            inputs[index] = (shape & 3) switch
            {
                0 => Edges[(shape >> 9) % (ulong)Edges.Length],
                // A fraction below 2⁻¹⁵: the values where the last steps are all there is.
                1 => (long)(payload & 0x1_FFFF),
                // Within 2⁻¹⁷ of one, where a rate or a ratio usually sits.
                2 => (RawOne - 0x8000) + (long)(payload & 0xFFFF),
                // Every magnitude the range holds, the payload shifted down by a shift the shape picks, so
                // each power of two gets about as many values as every other.
                _ => (long)((payload >> (int)((shape >> 2) & 63)) & long.MaxValue),
            };
        }

        return inputs;
    }

    /// <summary>
    /// SplitMix64's mixing rounds over the golden-ratio stride times <paramref name="counter"/>: integer
    /// multiply, xor and shift only, so the word is the same on every machine. Vigna's reference
    /// splitmix64.c (https://prng.di.unimi.it/splitmix64.c) advances its state by that stride a call.
    /// </summary>
    private static ulong Mixed(ulong counter)
    {
        var word = counter * 0x9E37_79B9_7F4A_7C15UL;
        word = (word ^ (word >> 30)) * 0xBF58_476D_1CE4_E5B9UL;
        word = (word ^ (word >> 27)) * 0x94D0_49BB_1331_11EBUL;

        return word ^ (word >> 31);
    }
}
