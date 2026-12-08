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

    // The two ends of what Exp answers, restated here as literals so the set is fixed by the test and not by
    // the function under test, exactly as RawOne above is.
    private const long LargestExponent = 92_288_378_626L;

    private const long SmallestExponent = -98_242_467_570L;

    // Both ends of Exp's range and one step inside each, zero and a step either side, one in both signs, and
    // the whole numbers nearest each end. The generator draws from these as well.
    private static readonly long[] ExponentEdges =
    [
        SmallestExponent,
        SmallestExponent + 1,
        LargestExponent,
        LargestExponent - 1,
        0,
        1,
        -1,
        RawOne,
        -RawOne,
        RawOne - 1,
        21 * RawOne,
        -22 * RawOne,
    ];

    // Both ends of what Log accepts and the corners in between: the smallest value and the next two, the
    // values either side of one where the answer is smallest, a half, the largest even power of two and the
    // top of the range. Zero is not among them - Log refuses it, which DMathLogTests holds it to.
    private static readonly long[] LogarithmEdges =
    [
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
        1L << 33,
    ];

    private static readonly long[] ExponentInputs = GenerateExponents();

    private static readonly long[] LogarithmInputs = GenerateLogarithms();

    // Generated once for the fixture: the functions whose range is the whole of Fixed64 are all measured
    // over this one set. Sqrt is one of them. Exp is not: its range is about ±21.5, so narrowing this set to
    // it - the plan before T12 looked at the cost - would put almost every input outside the range and
    // measure the refusal rather than the function, and it draws only values at or above zero while Exp's
    // whole lower half is negative. Exp has a set of its own below, shaped the same way over its own range.
    private static readonly long[] Inputs = Generate();

    /// <summary>
    /// goal.md asks <see cref="DMath.Sqrt"/> to be correctly rounded, which is an error of no units of the
    /// last place at all - not a bound, but the nearest value every time.
    /// </summary>
    [Test]
    public void Sqrt_OverTheWholeAcceptedRange_IsTheNearestValueToTheTrueRoot()
    {
        var (worst, raw) = WorstError(Inputs, DMath.Sqrt, AccuracyReference.Sqrt);

        Assert.That(
            worst,
            Is.EqualTo((Int128)0),
            FormattableString.Invariant($"worst error {worst} units of the last place, at raw {raw}"));
    }

    /// <summary>
    /// What <see cref="DMath.Exp"/> is worth over the whole range it answers. goal.md asks for a stated
    /// error bound rather than the nearest value every time, which no method reaches here: at the top of the
    /// range one unit of the last place is the 63rd bit of the result, so a mantissa of 64 bits cannot
    /// promise it. One unit is what the doc comment states and what this holds the function to.
    /// </summary>
    [Test]
    public void Exp_OverTheWholeAcceptedRange_IsWithinOneUnitOfTheLastPlace()
    {
        var (worst, raw) = WorstError(ExponentInputs, DMath.Exp, AccuracyReference.Exp);

        Assert.That(
            Int128.Abs(worst),
            Is.LessThanOrEqualTo((Int128)1),
            FormattableString.Invariant($"worst error {worst} units of the last place, at raw {raw}"));
    }

    /// <summary>
    /// What <see cref="DMath.Log"/> is worth over the whole range it accepts. goal.md asks for a stated
    /// error bound, and the doc comment states one unit of the last place, which is what the method can
    /// promise: the value it rounds sits within 2⁻⁶⁴ of the true logarithm, which cannot decide a logarithm
    /// nearer than that to midway between two values. Over this set no such input appears and the answer is
    /// the nearest value every time, so that - not the bound - is what this holds it to
    /// (work/m1-fixed-math/progress.md, T13).
    /// </summary>
    [Test]
    public void Log_OverTheWholeAcceptedRange_IsTheNearestValueToTheTrueLogarithm()
    {
        var (worst, raw) = WorstError(LogarithmInputs, DMath.Log, AccuracyReference.Log);

        Assert.That(
            worst,
            Is.EqualTo((Int128)0),
            FormattableString.Invariant($"worst error {worst} units of the last place, at raw {raw}"));
    }

    // The same check the other two sets get, for the same reason: a set that had quietly collapsed would
    // leave the measurement passing and saying nothing about the function.
    [Test]
    public void GeneratedLogarithms_AreTheSpreadLogIsMeasuredOver()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                LogarithmEdges.Where(edge => !LogarithmInputs.Contains(edge)),
                Is.Empty,
                "edges never generated");
            Assert.That(LogarithmInputs.Where(raw => raw <= 0), Is.Empty, "outside what Log accepts");

            // Measured over this set: 15,672 inputs sit within 2⁻¹⁷ of one, where the answer is smallest and
            // the whole logarithms of two taken out and added back cancel to nothing, and 29,833 are in the
            // last steps above zero, where it is most negative. 50,084 answers come out negative and 48,903
            // positive, with 1,013 exactly zero. The floors below are far under those and far over an
            // accident, as the two sets above are held.
            Assert.That(
                LogarithmInputs.Count(raw => raw >= RawOne - 0x8000 && raw <= RawOne + 0x8000),
                Is.GreaterThan(10_000),
                "around one");
            Assert.That(
                LogarithmInputs.Count(raw => raw < 0x1_FFFF), Is.GreaterThan(10_000), "near the bottom");

            // A bit per power of two some input falls on, bit 0 for a single step and bit 62 for the top of
            // the range: 63 of them is the whole spread of what Log accepts.
            Assert.That(
                MagnitudeExponentsReached(LogarithmInputs),
                Is.EqualTo((1UL << 63) - 1),
                "a bit per power of two");

            // And the answers span the range they are rounded into, in both signs: a set that only reached
            // values above one would never see a negative logarithm at all.
            Assert.That(
                LogarithmInputs.Count(raw => DMath.Log(Fixed64.FromRaw(raw)).Raw < 0),
                Is.GreaterThan(10_000),
                "a negative answer");
            Assert.That(
                LogarithmInputs.Count(raw => DMath.Log(Fixed64.FromRaw(raw)).Raw > 0),
                Is.GreaterThan(10_000),
                "a positive answer");
        });
    }

    // The same check the set above gets, for the same reason: a set that had quietly collapsed would leave
    // the measurement passing and saying nothing about the function.
    [Test]
    public void GeneratedExponents_AreTheSpreadExpIsMeasuredOver()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                ExponentEdges.Where(edge => !ExponentInputs.Contains(edge)), Is.Empty, "edges never generated");

            // Measured over this set: 14,564 inputs sit within a million steps of the top of the range and
            // 14,503 within a million of the bottom, which is where the answer is largest and smallest and
            // the rounding hardest. 47,961 are negative, so neither half of the range is left to chance.
            // 15,662 answers land in the top quarter of the range and 15,480 come out as a single step. The
            // floors below are far under those and far over an accident, as the set above's are.
            Assert.That(
                ExponentInputs.Count(raw => raw > LargestExponent - 0x100000),
                Is.GreaterThan(10_000),
                "just under the top");
            Assert.That(
                ExponentInputs.Count(raw => raw < SmallestExponent + 0x100000),
                Is.GreaterThan(10_000),
                "just over the bottom");
            Assert.That(ExponentInputs.Count(raw => raw < 0), Is.GreaterThan(40_000), "negative");

            // Every power of two an exponent's distance from zero can fall on: the range reaches just past
            // 2³⁶, so 37 of them is the whole spread.
            Assert.That(ExponentMagnitudesReached(), Is.EqualTo((1UL << 37) - 1), "a bit per power of two");

            // And the results span the range they are rounded into, from a single step to the top: a set
            // that only ever reached small answers would never see the rounding that the bound is about.
            Assert.That(
                ExponentInputs.Count(raw => DMath.Exp(Fixed64.FromRaw(raw)).Raw > 1L << 62),
                Is.GreaterThan(1_000),
                "an answer in the top quarter of the range");
            Assert.That(
                ExponentInputs.Count(raw => DMath.Exp(Fixed64.FromRaw(raw)).Raw == 1),
                Is.GreaterThan(1_000),
                "an answer of a single step");
        });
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
            Assert.That(
                MagnitudeExponentsReached(Inputs), Is.EqualTo((1UL << 63) - 1), "a bit per power of two");
        });
    }

    /// <summary>
    /// Log's own input set: an edge, a value either side of one, a value in the last steps above zero, a
    /// value just under the top, or any magnitude the range holds. Drawn from the same mixing rounds as the
    /// two sets above, from counter words past the ones they use, so none of the three moves when another
    /// changes. Spread over magnitudes rather than uniformly: drawn uniformly, every input would sit above
    /// 2²¹ and the answer would never come out small, which is the half of the range the whole numbers of
    /// logarithms of two have to cancel in (work/m1-fixed-math/progress.md, T13).
    /// </summary>
    private static long[] GenerateLogarithms()
    {
        var inputs = new long[InputCount];
        for (var index = 0; index < inputs.Length; index++)
        {
            var counter = (InputCount * 4UL) + ((ulong)index * 2);
            var shape = Mixed(counter);
            var payload = Mixed(counter + 1);
            inputs[index] = (shape & 7) switch
            {
                0 => LogarithmEdges[(shape >> 9) % (ulong)LogarithmEdges.Length],
                // Within 2⁻¹⁷ of one, where the answer is nearest to zero.
                1 => (RawOne - 0x8000) + (long)(payload % 0x10001),
                // The last steps above zero, where the answer is most negative.
                2 => 1 + (long)(payload % 0x1_FFFF),
                3 => long.MaxValue - (long)(payload % 0x100000),
                _ => MagnitudeLogAccepts(shape, payload),
            };
        }

        return inputs;
    }

    /// <summary>
    /// A value of any magnitude Log accepts: the payload shifted down by a shift the shape picks, so each
    /// power of two gets about as many values as every other, and never zero, which Log refuses.
    /// </summary>
    private static long MagnitudeLogAccepts(ulong shape, ulong payload)
    {
        var shift = (int)((shape >> 3) % 63);

        return (long)(((payload & long.MaxValue) >> shift) | 1);
    }

    /// <summary>
    /// Exp's own input set: an edge, a value around zero, a value just inside either end of the range, or
    /// any exponent the range holds. Drawn from the same mixing rounds as the set above, from counter words
    /// past the ones it uses, so neither set moves when the other changes.
    /// </summary>
    private static long[] GenerateExponents()
    {
        var inputs = new long[InputCount];
        for (var index = 0; index < inputs.Length; index++)
        {
            var counter = (InputCount * 2UL) + ((ulong)index * 2);
            var shape = Mixed(counter);
            var payload = Mixed(counter + 1);
            inputs[index] = (shape & 7) switch
            {
                0 => ExponentEdges[(shape >> 9) % (ulong)ExponentEdges.Length],
                // The last steps either side of zero, where the answer is nearest to one.
                1 => (long)(payload % 0x20000) - 0x10000,
                2 => LargestExponent - (long)(payload % 0x100000),
                3 => SmallestExponent + (long)(payload % 0x100000),
                _ => ExponentOfEveryMagnitude(shape, payload),
            };
        }

        return inputs;
    }

    /// <summary>
    /// An exponent of any magnitude the range holds, in either sign: the payload brought inside the half of
    /// the range the sign bit picks and then shifted down by a shift the shape picks, so each power of two
    /// gets about as many values as every other. Drawn uniformly instead, the magnitudes below 2²¹ would
    /// never appear at all - a millionth of the range is a millionth of the draws.
    /// </summary>
    private static long ExponentOfEveryMagnitude(ulong shape, ulong payload)
    {
        var shift = (int)((shape >> 3) % 37);

        return (shape & 0x100) != 0
            ? -(long)((payload % (-SmallestExponent + 1)) >> shift)
            : (long)((payload % (LargestExponent + 1)) >> shift);
    }

    private static ulong ExponentMagnitudesReached()
    {
        var reached = 0UL;
        foreach (var raw in ExponentInputs)
        {
            var magnitude = (ulong)(raw < 0 ? -raw : raw);
            reached |= magnitude == 0 ? 0 : 1UL << (63 - BitOperations.LeadingZeroCount(magnitude));
        }

        return reached;
    }

    /// <summary>
    /// A bit per power of two that some input in <paramref name="inputs"/> falls on, bit 0 for a single step
    /// and bit 62 for the top of the range. The sets it is used on hold no negative value.
    /// </summary>
    private static ulong MagnitudeExponentsReached(long[] inputs)
    {
        var reached = 0UL;
        foreach (var raw in inputs)
        {
            reached |= raw == 0 ? 0 : 1UL << (63 - BitOperations.LeadingZeroCount((ulong)raw));
        }

        return reached;
    }

    /// <summary>
    /// The largest error <paramref name="function"/> makes against <paramref name="reference"/> over the
    /// input set, and the raw value it was made on. Signed, so a function that leans one way can be read as
    /// leaning rather than only as wrong.
    /// </summary>
    private static (Int128 Worst, long Raw) WorstError(
        long[] inputs, Func<Fixed64, Fixed64> function, Func<Fixed64, BigInteger> reference)
    {
        Int128 worst = 0;
        long worstRaw = 0;
        foreach (var raw in inputs)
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
