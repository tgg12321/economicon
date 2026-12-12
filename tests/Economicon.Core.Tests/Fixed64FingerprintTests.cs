// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The same-bits check: every <see cref="Fixed64"/> operation and every <see cref="DMath"/> function run over
/// one fixed set of a million generated inputs, the outcome of each input folded into one 64-bit fingerprint,
/// and that fingerprint compared with a constant. CI runs this on Windows x64, Linux x64 and macOS ARM64, so a
/// result that differs by one step on one machine turns the row for that operation red on that machine alone.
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

    // A third shaped value per input, for the functions that take three arguments. The pairs use counter
    // words 0 to 3,999,999, so this stream starts past them and leaves every pair - and so every fingerprint
    // already recorded over them - bit for bit as it was.
    private static readonly long[] Bounds = GenerateBounds();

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

        // The three ways a value leaves tier L: the text a person reads and the two conversions out to
        // floating point, the float one being what a published row carries to the frame
        // (work/m4-publication/progress.md, T2). Their constants can be nothing like the rows above: one
        // folds text a character at a time and the others the bits of a float or a double.
        yield return Operation("text", 0xC018_2A7B_F173_EBC8, (left, _) => Bits(Raw(left).ToString()));
        yield return Operation("to double", 0x5C16_553B_4DE7_41D2, (left, _) => Bits(BitConverter.DoubleToInt64Bits((double)Raw(left))));
        yield return Operation("to float", 0x0CD5_9AB0_B9BF_5229, (left, _) => Bits((long)BitConverter.SingleToInt32Bits((float)Raw(left))));
    }

    // One row per function, as the operations have (work/m1-fixed-math/questions.md, A3). The exact
    // functions pick one of their arguments, so a row that moved would mean the pick itself differed.
    //
    // Each function's two rows carry the same constant, and must: Q32.32 puts the point in a fixed place, so
    // a Fixed64's sign and order are its raw count's, and both rows are the same arithmetic over the same
    // bits of the same inputs. They are still two rows, not one - a Fixed64 overload that started picking the
    // other argument would move its row and leave the long row where it was.
    private static IEnumerable<TestCaseData> Functions()
    {
        yield return Function("Abs of long", 0x818C_3A45_9956_3285, (value, _, _) => Bits(DMath.Abs(value)));
        yield return Function("Abs of Fixed64", 0x818C_3A45_9956_3285, (value, _, _) => Bits(DMath.Abs(Raw(value))));
        yield return Function("Sign of long", 0x581B_77ED_4317_4902, (value, _, _) => Sign(DMath.Sign(value)));
        yield return Function("Sign of Fixed64", 0x581B_77ED_4317_4902, (value, _, _) => Sign(DMath.Sign(Raw(value))));
        yield return Function("Min of long", 0xB3DF_DB1B_1917_9B39, (left, right, _) => Bits(DMath.Min(left, right)));
        yield return Function("Min of Fixed64", 0xB3DF_DB1B_1917_9B39, (left, right, _) => Bits(DMath.Min(Raw(left), Raw(right))));
        yield return Function("Max of long", 0x3388_5187_48C6_AE4C, (left, right, _) => Bits(DMath.Max(left, right)));
        yield return Function("Max of Fixed64", 0x3388_5187_48C6_AE4C, (left, right, _) => Bits(DMath.Max(Raw(left), Raw(right))));
        yield return Function("Clamp of long", 0x9373_F32F_9836_63E1, (value, minimum, maximum) => Bits(DMath.Clamp(value, minimum, maximum)));
        yield return Function("Clamp of Fixed64", 0x9373_F32F_9836_63E1, (value, minimum, maximum) => Bits(DMath.Clamp(Raw(value), Raw(minimum), Raw(maximum))));

        // The four ways out to a long. These have one row each, not two: they take a Fixed64 and give a long,
        // so there is no second overload to disagree with. Their answers are whole numbers rather than raw
        // step counts, which is why their constants look nothing like the rows above.
        yield return Function("Floor", 0x56ED_57A2_5FA7_1735, (value, _, _) => Bits(DMath.Floor(Raw(value))));
        yield return Function("Ceiling", 0xC1B1_1327_BF53_24E7, (value, _, _) => Bits(DMath.Ceiling(Raw(value))));
        yield return Function("Round", 0x072F_F4AF_6F0C_7C20, (value, _, _) => Bits(DMath.Round(Raw(value))));
        yield return Function("Truncate", 0x71CF_B97D_FFDC_8E68, (value, _, _) => Bits(DMath.Truncate(Raw(value))));

        // The helpers for counts and money, run over the pairs as longs of units rather than step counts.
        // Three of the four carry a constant an operation above already records, and must: a checked sum or
        // difference of two longs is the arithmetic Fixed64's add and subtract do over the same bits, and
        // scaling an amount by a rate is the arithmetic its multiply does. They are still rows of their own -
        // a helper that started rounding differently, or stopped checking its range, would move its row and
        // leave the operation's where it was. Multiply is the one new constant: no Fixed64 operation gives the
        // exact product of two longs.
        yield return Function("Add of long", 0x8FBF_A2D5_42CF_CC60, (left, right, _) => Bits(DMath.Add(left, right)));
        yield return Function("Subtract of long", 0x5E1A_6B38_E855_F5D2, (left, right, _) => Bits(DMath.Subtract(left, right)));
        yield return Function("Multiply of long", 0x2EC2_3F39_3123_61BE, (left, right, _) => Bits(DMath.Multiply(left, right)));
        yield return Function("Scale", 0x8FDA_FD15_3C59_C57C, (amount, rateRaw, _) => Bits(DMath.Scale(amount, Raw(rateRaw))));

        // The approximated functions, each a row of its own. Sqrt's constant is new and can be nothing else:
        // no operation above takes a root, and about half the inputs are negative, so the row folds as many
        // refusals as results.
        yield return Function("Sqrt", 0xB33C_8CBC_253A_630F, (value, _, _) => Bits(DMath.Sqrt(Raw(value))));
        yield return Function("Exp", 0x2F45_963E_9F9C_3952, (value, _, _) => Bits(DMath.Exp(Raw(value))));
        yield return Function("Log", 0xB456_E5F3_7105_A95F, (value, _, _) => Bits(DMath.Log(Raw(value))));

        // Pow is the only row that folds all four outcomes: a result, an overflow, a divide by zero for a
        // base of zero to a negative power, and a refusal for a negative base.
        yield return Function("Pow", 0x2E0F_9525_CAE9_8449, (value, exponent, _) => Bits(DMath.Pow(Raw(value), Raw(exponent))));
    }

    [TestCaseSource(nameof(Operations))]
    public void Operation_OverAMillionGeneratedInputs_FoldsToItsRecordedFingerprint(
        string operation, ulong expected, Func<long, long, ulong> run)
    {
        var fingerprint = FingerprintOf((left, right, _) => run(left, right));

        Assert.That(
            fingerprint,
            Is.EqualTo(expected),
            FormattableString.Invariant($"Fixed64 {operation} folded to 0x{fingerprint:X16}"));
    }

    [TestCaseSource(nameof(Functions))]
    public void Function_OverAMillionGeneratedInputs_FoldsToItsRecordedFingerprint(
        string function, ulong expected, Func<long, long, long, ulong> run)
    {
        var fingerprint = FingerprintOf(run);

        Assert.That(
            fingerprint,
            Is.EqualTo(expected),
            FormattableString.Invariant($"DMath {function} folded to 0x{fingerprint:X16}"));
    }

    // Without this the rows above could all pass over a set that had quietly collapsed - every input zero,
    // say - and say nothing about any machine. It checks the set is the one the goal asks for: the edges,
    // values around zero and around one, and every magnitude in between.
    [Test]
    public void GeneratedInputs_AreTheSpreadTheFingerprintsAreTakenOver()
    {
        Assert.Multiple(() =>
        {
            Assert.That(EdgesMissingFrom(PairSides()), Is.Empty, "edges never generated");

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
            Assert.That(
                MagnitudeExponentsReached(PairSides()),
                Is.EqualTo(ulong.MaxValue),
                "a bit per power of two reached");
        });
    }

    // The bounds the three-argument rows fold come from a stream of their own, so they need the check the
    // pairs get: a stream that quietly collapsed would leave those rows saying nothing about any machine.
    [Test]
    public void GeneratedBounds_AreTheSameSpreadAsThePairs()
    {
        Assert.Multiple(() =>
        {
            Assert.That(EdgesMissingFrom(Bounds), Is.Empty, "edges never generated");

            // Measured over this stream, 347,792 bounds fall around zero and 344,877 around one. The floor is
            // the one the pairs are held to, for the same reason.
            Assert.That(
                Bounds.Count(bound => Magnitude(bound) is > 0 and < 0x1_FFFF),
                Is.GreaterThan(100_000),
                "around zero");
            Assert.That(
                Bounds.Count(bound => Magnitude(bound) is >= RawOne - 0x8000 and <= RawOne + 0x8000),
                Is.GreaterThan(100_000),
                "around one");
            Assert.That(
                MagnitudeExponentsReached(Bounds),
                Is.EqualTo(ulong.MaxValue),
                "a bit per power of two reached");
        });
    }

    // The two operations with a failure path each: proof that the fingerprints above fold real overflows and
    // a real divide by zero, and not only values that happened to fit.
    [Test]
    public void GeneratedInputs_ForMultiplyAndDivide_ReachAResultAnOverflowAndADivideByZero()
    {
        Assert.Multiple(() =>
        {
            Assert.That(OutcomeKindsReached((left, right, _) => Bits(Raw(left) * Raw(right))), Is.EqualTo(new ulong[] { 0, 1 }));
            Assert.That(OutcomeKindsReached((left, right, _) => Bits(Raw(left) / Raw(right))), Is.EqualTo(new ulong[] { 0, 1, 2 }));
        });
    }

    // The same for the two functions that can fail, and for the three answers a clamp chooses between: a row
    // whose inputs only ever reached one of them would fingerprint a third of the function.
    [Test]
    public void GeneratedInputs_ForTheDMathFunctions_ReachEveryOutcomeTheyGive()
    {
        Assert.Multiple(() =>
        {
            Assert.That(OutcomeKindsReached((value, _, _) => Bits(DMath.Abs(value))), Is.EqualTo(new ulong[] { 0, 1 }));
            Assert.That(
                OutcomeKindsReached((value, minimum, maximum) => Bits(DMath.Clamp(value, minimum, maximum))),
                Is.EqualTo(new ulong[] { 0, 3 }));
            Assert.That(
                CountOfTriplesWhere((value, minimum, maximum) => minimum <= maximum && value < minimum),
                Is.GreaterThan(0),
                "clamped up to the minimum");
            Assert.That(
                CountOfTriplesWhere((value, minimum, maximum) => minimum <= maximum && value > maximum),
                Is.GreaterThan(0),
                "clamped down to the maximum");
            Assert.That(
                CountOfTriplesWhere((value, minimum, maximum) => value >= minimum && value <= maximum),
                Is.GreaterThan(0),
                "left alone between the bounds");

            // Each money helper gives a result for some pairs and overflows on others, so none of their rows
            // folds one outcome a million times over.
            Assert.That(OutcomeKindsReached((left, right, _) => Bits(DMath.Add(left, right))), Is.EqualTo(new ulong[] { 0, 1 }));
            Assert.That(OutcomeKindsReached((left, right, _) => Bits(DMath.Subtract(left, right))), Is.EqualTo(new ulong[] { 0, 1 }));
            Assert.That(OutcomeKindsReached((left, right, _) => Bits(DMath.Multiply(left, right))), Is.EqualTo(new ulong[] { 0, 1 }));
            Assert.That(
                OutcomeKindsReached((amount, rateRaw, _) => Bits(DMath.Scale(amount, Raw(rateRaw)))),
                Is.EqualTo(new ulong[] { 0, 1 }));

            // Sqrt takes zero and above and refuses the rest, so its row folds both: a row whose inputs were
            // all one sign would fingerprint half the function.
            Assert.That(
                OutcomeKindsReached((value, _, _) => Bits(DMath.Sqrt(Raw(value)))),
                Is.EqualTo(new ulong[] { 0, 3 }));

            // Exp answers over about 21.5 either side of zero and overflows above that, so its row folds
            // both as well. Everything below its lower end is an answer of zero rather than a refusal, which
            // is why the kinds here are a result and an overflow and nothing else.
            Assert.That(
                OutcomeKindsReached((value, _, _) => Bits(DMath.Exp(Raw(value)))),
                Is.EqualTo(new ulong[] { 0, 1 }));

            // Log answers above zero and refuses zero and below, so its row folds both, as Sqrt's does.
            // Nothing it answers can overflow, which is why no overflow is among its kinds.
            Assert.That(
                OutcomeKindsReached((value, _, _) => Bits(DMath.Log(Raw(value)))),
                Is.EqualTo(new ulong[] { 0, 3 }));

            // Pow reaches all four: a result, an overflow past the top of the range, a divide by zero where
            // the base is zero and the exponent negative, and a refusal where the base is negative. No
            // other row folds more than two, so this is the one input set that has to carry all of them.
            Assert.That(
                OutcomeKindsReached((value, exponent, _) => Bits(DMath.Pow(Raw(value), Raw(exponent)))),
                Is.EqualTo(new ulong[] { 0, 1, 2, 3 }));
        });
    }

    // None of the four can fail, so the outcome kinds the two tests above check say nothing about them. What
    // their rows need instead is that the inputs reach the cases where the four disagree: a fraction at all, a
    // fraction exactly midway, and a value whose rounding up leaves the whole numbers a Fixed64 holds.
    [Test]
    public void GeneratedInputs_ForTheConversionsOutToLong_ReachAFractionAMidwayValueAndTheTop()
    {
        Assert.Multiple(() =>
        {
            // Measured over this set: 918,056 inputs carry a fraction, 31,254 of them exactly half a whole
            // number, and 30,919 round up past int.MaxValue. The floors are far under those and far over an
            // accident, as the spread checks above are.
            Assert.That(
                CountOfLeftsWhere(raw => (raw & (RawOne - 1)) != 0), Is.GreaterThan(100_000), "a fraction");
            Assert.That(
                CountOfLeftsWhere(raw => (raw & (RawOne - 1)) == RawOne / 2),
                Is.GreaterThan(1_000),
                "exactly midway");
            Assert.That(
                CountOfLeftsWhere(raw => DMath.Ceiling(Raw(raw)) > int.MaxValue),
                Is.GreaterThan(1_000),
                "rounded up past the highest whole number a Fixed64 holds");
        });
    }

    private static TestCaseData Operation(string name, ulong expected, Func<long, long, ulong> run) =>
        new TestCaseData(name, expected, run).SetArgDisplayNames(name);

    private static TestCaseData Function(string name, ulong expected, Func<long, long, long, ulong> run) =>
        new TestCaseData(name, expected, run).SetArgDisplayNames(name);

    private static long[] EdgesMissingFrom(IEnumerable<long> raws) =>
        Edges.Where(edge => !raws.Contains(edge)).ToArray();

    // Both sides of every pair, one after the other, for the checks that look at values rather than pairs.
    private static IEnumerable<long> PairSides()
    {
        foreach (var (left, right) in Pairs)
        {
            yield return left;
            yield return right;
        }
    }

    private static int CountOfMagnitudesWhere(Func<ulong, bool> holds) =>
        Pairs.Count(pair => holds(Magnitude(pair.Left)) || holds(Magnitude(pair.Right)));

    private static int CountOfLeftsWhere(Func<long, bool> holds) => Pairs.Count(pair => holds(pair.Left));

    private static int CountOfTriplesWhere(Func<long, long, long, bool> holds) =>
        Pairs.Where((pair, index) => holds(pair.Left, pair.Right, Bounds[index])).Count();

    // The lowest value's distance from zero is 2⁶³, which no long holds, so it is taken unsigned: negating it
    // wraps to the bit pattern that reads as 2⁶³.
    private static ulong Magnitude(long raw) => (ulong)(raw < 0 ? unchecked(-raw) : raw);

    /// <summary>
    /// A bit per power of two that some input's distance from zero falls on, bit 0 for a single step and bit
    /// 63 for the lowest value. All 64 set is what "a spread over the whole range" means here.
    /// </summary>
    private static ulong MagnitudeExponentsReached(IEnumerable<long> raws)
    {
        var reached = 0UL;
        foreach (var raw in raws)
        {
            reached |= ExponentBit(raw);
        }

        return reached;
    }

    private static ulong ExponentBit(long raw)
    {
        var magnitude = Magnitude(raw);

        return magnitude == 0 ? 0 : 1UL << (63 - BitOperations.LeadingZeroCount(magnitude));
    }

    private static ulong[] OutcomeKindsReached(Func<long, long, long, ulong> run) =>
        Pairs.Select((pair, index) => Outcome(run, pair.Left, pair.Right, Bounds[index]).Kind)
            .Distinct()
            .Order()
            .ToArray();

    private static Fixed64 Raw(long raw) => Fixed64.FromRaw(raw);

    private static ulong Bits(Fixed64 value) => (ulong)value.Raw;

    private static ulong Bits(long raw) => (ulong)raw;

    // A text folded into one word, character by character, with the step the fingerprint itself folds with.
    // The decimal text is what a person and econ's JSON read, so every machine has to agree on it character
    // for character (work/m1-fixed-math/progress.md, T16).
    private static ulong Bits(string text)
    {
        var folded = OffsetBasis;
        foreach (var character in text)
        {
            folded = Fold(folded, character);
        }

        return folded;
    }

    private static ulong Flag(bool value) => value ? 1UL : 0UL;

    private static ulong Sign(int comparison) => (ulong)(long)comparison;

    /// <summary>
    /// The fingerprint of <paramref name="run"/> over the whole input set: two words folded per input, the
    /// kind of outcome and its bits, so a result that happens to equal a marker cannot pass for a throw. A
    /// function of fewer than three arguments ignores the ones it does not take, as negate ignores the right.
    /// </summary>
    private static ulong FingerprintOf(Func<long, long, long, ulong> run)
    {
        var fingerprint = OffsetBasis;
        for (var index = 0; index < Pairs.Length; index++)
        {
            var (left, right) = Pairs[index];
            var (kind, bits) = Outcome(run, left, right, Bounds[index]);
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
    private static (ulong Kind, ulong Bits) Outcome(
        Func<long, long, long, ulong> run, long left, long right, long third)
    {
        try
        {
            return (0, run(left, right, third));
        }
        catch (OverflowException)
        {
            return (1, 0);
        }
        catch (DivideByZeroException)
        {
            return (2, 0);
        }
        catch (ArgumentOutOfRangeException)
        {
            return (3, 0);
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

    private static long[] GenerateBounds()
    {
        var bounds = new long[InputCount];
        for (var index = 0; index < bounds.Length; index++)
        {
            // Two words a bound, shaped exactly as a side of a pair is, so a bound is as likely to be an edge
            // or a value near one as either side is - and about half the inputs cross the bounds, which is
            // the failure every machine has to agree on.
            var counter = (InputCount * 4UL) + ((ulong)index * 2);
            bounds[index] = Shaped(Mixed(counter), Mixed(counter + 1));
        }

        return bounds;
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
