// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The same-bits check: each function run over one fixed set of a million generated arguments, the bits of
/// every result folded into one 64-bit fingerprint, and that fingerprint compared with a constant. CI runs
/// this on Windows x64, Linux x64 and macOS ARM64, so a result that differs by one step on one machine turns
/// that function's row red on that machine alone. A sample of the same arguments folds in the fast tier, so a
/// change of answer shows up between two steps of work rather than only on CI.
/// </summary>
public class FingerprintTests
{
    private const int Sample = 1_000;

    private const int Sweep = 1_000_000;

    // FNV-1a's 64-bit offset basis and prime.
    private const ulong OffsetBasis = 14695981039346656037UL;

    private const ulong Prime = 1099511628211UL;

    [Test]
    public void Exp_OverASampleOfArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Exp", Sample, 0x2C88_15E4_3514_2A77, Arguments.ForExponential, FMath.Exp);

    [Test]
    public void Log_OverASampleOfArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Log", Sample, 0x0DC5_9F93_EFF5_4E1D, Arguments.ForLogarithm, FMath.Log);

    [Test]
    public void Log10_OverASampleOfArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Log10", Sample, 0xADC1_1F13_270F_3036, Arguments.ForLogarithm, FMath.Log10);

    [Test]
    public void Pow_OverASampleOfPairs_FoldsToItsRecordedFingerprint() =>
        AssertPowersFoldTo(Sample, 0x8F10_97E7_C20B_543C);

    [Test]
    public void Sin_OverASampleOfAngles_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Sin", Sample, 0x4B87_B87A_2DB5_E54C, Arguments.ForAngle, FMath.Sin);

    [Test]
    public void Cos_OverASampleOfAngles_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Cos", Sample, 0xFA98_DFAF_0C45_D738, Arguments.ForAngle, FMath.Cos);

    [Test]
    public void Tan_OverASampleOfAngles_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Tan", Sample, 0xA23C_730D_3979_D4D2, Arguments.ForAngle, FMath.Tan);

    [Test]
    public void SinCos_OverASampleOfAngles_FoldsToItsRecordedFingerprint() =>
        AssertSinCosFoldsTo(Sample, 0xFA22_5EB8_1494_1A21);

    [Test]
    [Category("Slow")]
    public void Exp_OverAMillionArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Exp", Sweep, 0xEE5D_78CD_8721_2ACB, Arguments.ForExponential, FMath.Exp);

    [Test]
    [Category("Slow")]
    public void Log_OverAMillionArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Log", Sweep, 0x0D85_F3CE_1106_4E15, Arguments.ForLogarithm, FMath.Log);

    [Test]
    [Category("Slow")]
    public void Log10_OverAMillionArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Log10", Sweep, 0x6294_2BA7_1C04_D09B, Arguments.ForLogarithm, FMath.Log10);

    [Test]
    [Category("Slow")]
    public void Pow_OverAMillionPairs_FoldsToItsRecordedFingerprint() =>
        AssertPowersFoldTo(Sweep, 0xA083_DE79_38FB_9B93);

    [Test]
    [Category("Slow")]
    public void Sin_OverAMillionAngles_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Sin", Sweep, 0xD986_7E21_6E1B_13A4, Arguments.ForAngle, FMath.Sin);

    [Test]
    [Category("Slow")]
    public void Cos_OverAMillionAngles_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Cos", Sweep, 0xBBF3_4C3B_33A6_1BF6, Arguments.ForAngle, FMath.Cos);

    [Test]
    [Category("Slow")]
    public void Tan_OverAMillionAngles_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Tan", Sweep, 0xE406_899F_FF15_64DB, Arguments.ForAngle, FMath.Tan);

    [Test]
    [Category("Slow")]
    public void SinCos_OverAMillionAngles_FoldsToItsRecordedFingerprint() =>
        AssertSinCosFoldsTo(Sweep, 0x30D8_0FE6_8C5A_ACC7);

    /// <summary>
    /// Without this the folds above could pass over a set that had quietly collapsed - every argument the
    /// same, say - and say nothing about any machine. The exponential's row has to fold every kind of result
    /// the function gives: one within a rounding of the largest double, a zero one, the subnormal results
    /// between them, and ordinary results of both signs of argument. The set stops just short of the argument
    /// whose result overflows, because the accuracy tests measure the same arguments against a reference that
    /// holds a number rather than an infinity; the overflow itself is a special value with a test of its own.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void ExponentialArguments_ReachEveryKindOfResultTheExponentialGives()
    {
        var nearTheLargest = 0;
        var zero = 0;
        var subnormal = 0;
        var aboveOne = 0;
        var belowOne = 0;
        for (var counter = 0L; counter < Sweep; counter++)
        {
            var result = FMath.Exp(Arguments.ForExponential(counter));
            if (result > 1.7e308) { nearTheLargest++; }

            if (result == 0.0) { zero++; }
            else if (result < 2.2250738585072014e-308) { subnormal++; }
            else if (result > 1.0) { aboveOne++; }
            else if (result < 1.0) { belowOne++; }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Exp over {Sweep} arguments: {nearTheLargest} within a rounding of the largest double, {zero} zero, {subnormal} subnormal, {aboveOne} above one, {belowOne} below one"));

        // The floors are far under the counts measured over this set (19,871 within a rounding of the
        // largest double, 66,251 zero, 149,310 subnormal, 387,362 above one, 325,470 below one) and far over an
        // accident: a generator edit that left a kind of result reachable by a handful of arguments is as
        // wrong as one that lost it.
        Assert.Multiple(() =>
        {
            Assert.That(nearTheLargest, Is.GreaterThan(100), "a result within a rounding of the largest double");
            Assert.That(zero, Is.GreaterThan(10_000), "a result rounded to zero");
            Assert.That(subnormal, Is.GreaterThan(10_000), "a subnormal result");
            Assert.That(aboveOne, Is.GreaterThan(10_000), "a result above one");
            Assert.That(belowOne, Is.GreaterThan(10_000), "a result below one");
        });
    }

    /// <summary>
    /// The same for the logarithms: their row has to fold the arguments where the parts of the answer cancel
    /// (just either side of one), the subnormal arguments whose mantissa has to be scaled up first, and both
    /// ends of what a double holds.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void LogarithmArguments_ReachTheHardCasesTheLogarithmsHave()
    {
        var nearOne = 0;
        var subnormal = 0;
        var large = 0;
        var small = 0;
        var exponentsReached = 0;
        var exponentSeen = new bool[2047];
        for (var counter = 0L; counter < Sweep; counter++)
        {
            var argument = Arguments.ForLogarithm(counter);
            if (argument is > 0.9999990463256836 and < 1.0000009536743164) { nearOne++; }
            if (argument < 2.2250738585072014e-308) { subnormal++; }
            if (argument > 1e300) { large++; }
            if (argument < 1e-300) { small++; }

            var exponent = (int)(BitConverter.DoubleToInt64Bits(argument) >> 52);
            if (!exponentSeen[exponent])
            {
                exponentSeen[exponent] = true;
                exponentsReached++;
            }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Log over {Sweep} arguments: {nearOne} within 2^-20 of one, {subnormal} subnormal, {large} over 1e300, {small} under 1e-300, {exponentsReached} of 2047 exponents"));

        // Measured over this set: 158,460 arguments within 2^-20 of one, 150,462 subnormal, 8,607 over 1e300,
        // 195,982 under 1e-300, and every one of the 2,047 exponents a finite positive double has.
        Assert.Multiple(() =>
        {
            Assert.That(nearOne, Is.GreaterThan(10_000), "an argument within 2^-20 of one");
            Assert.That(subnormal, Is.GreaterThan(10_000), "a subnormal argument");
            Assert.That(large, Is.GreaterThan(100), "an argument over 1e300");
            Assert.That(small, Is.GreaterThan(10_000), "an argument under 1e-300");
            Assert.That(exponentsReached, Is.EqualTo(2047), "every exponent a finite positive double has");
        });
    }

    /// <summary>
    /// The same for the power, whose pairs have to reach what no single argument can: a negative base with a
    /// whole exponent, where the sign of the result is the exponent's parity; a base beside one against an
    /// exponent of billions, where the whole result rests on bits a double does not hold; subnormal bases and
    /// subnormal results; and the exponents that take a finite base past both ends of the range.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void PowerPairs_ReachEveryKindOfPairThePowerTakes()
    {
        var negativeBase = 0;
        var wholeExponent = 0;
        var hugeExponent = 0;
        var subnormalBase = 0;
        var subnormalResult = 0;
        var infinite = 0;
        var zero = 0;
        for (var counter = 0L; counter < Sweep; counter++)
        {
            var (theBase, exponent) = Arguments.ForPower(counter);
            var size = theBase < 0.0 ? -theBase : theBase;
            if (theBase < 0.0) { negativeBase++; }
            if (exponent == (long)exponent && exponent != 0.0) { wholeExponent++; }
            if (exponent > 1e9 || exponent < -1e9) { hugeExponent++; }
            if (size < 2.2250738585072014e-308) { subnormalBase++; }

            var result = FMath.Pow(theBase, exponent);
            var resultSize = result < 0.0 ? -result : result;
            if (resultSize == 0.0) { zero++; }
            else if (double.IsInfinity(result)) { infinite++; }
            else if (resultSize < 2.2250738585072014e-308) { subnormalResult++; }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Pow over {Sweep} pairs: {negativeBase} negative bases, {wholeExponent} whole exponents, {hugeExponent} exponents over a billion, {subnormalBase} subnormal bases, {subnormalResult} subnormal results, {infinite} infinite, {zero} zero"));

        // Measured over this set: 156,899 negative bases, 281,513 whole exponents, 145,120 exponents over a
        // billion, 133,957 subnormal bases, 89,051 subnormal results, 38,959 infinite and 35,358 zero. The
        // floors sit far under those and far over an accident.
        Assert.Multiple(() =>
        {
            Assert.That(negativeBase, Is.GreaterThan(10_000), "a negative base");
            Assert.That(wholeExponent, Is.GreaterThan(10_000), "a whole exponent");
            Assert.That(hugeExponent, Is.GreaterThan(1_000), "an exponent over a billion");
            Assert.That(subnormalBase, Is.GreaterThan(10_000), "a subnormal base");
            Assert.That(subnormalResult, Is.GreaterThan(1_000), "a subnormal result");
            Assert.That(infinite, Is.GreaterThan(10_000), "an infinite result");
            Assert.That(zero, Is.GreaterThan(10_000), "a result rounded to zero");
        });
    }

    /// <summary>
    /// The same for the angles, whose sizes decide how the reduction works: the angles a game works in, the
    /// angles so large that only the wide table can reduce them, the angles at the far end of what a double
    /// holds, and the tiny angles the functions answer straight away.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void AngleArguments_ReachEverySizeADoubleHolds()
    {
        var insideAQuarterTurn = 0;
        var pastTheTable = 0;
        var huge = 0;
        var tiny = 0;
        var exponentsReached = 0;
        var exponentSeen = new bool[2047];
        for (var counter = 0L; counter < Sweep; counter++)
        {
            var angle = Arguments.ForAngle(counter);
            var size = angle < 0.0 ? -angle : angle;
            if (size <= 0.7853981633974483) { insideAQuarterTurn++; }
            if (size > 1e9) { pastTheTable++; }
            if (size > 1e300) { huge++; }
            if (size is > 0.0 and < 1e-30) { tiny++; }

            var exponent = (int)((BitConverter.DoubleToInt64Bits(angle) >> 52) & 0x7FF);
            if (!exponentSeen[exponent])
            {
                exponentSeen[exponent] = true;
                exponentsReached++;
            }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Angles over {Sweep} arguments: {insideAQuarterTurn} inside a quarter turn, {pastTheTable} over a billion, {huge} over 1e300, {tiny} under 1e-30, {exponentsReached} of 2047 exponents"));

        // The floors sit far under the counts measured over this set and far over an accident.
        Assert.Multiple(() =>
        {
            Assert.That(insideAQuarterTurn, Is.GreaterThan(10_000), "an angle inside a quarter turn");
            Assert.That(pastTheTable, Is.GreaterThan(10_000), "an angle over a billion");
            Assert.That(huge, Is.GreaterThan(1_000), "an angle over 1e300");
            Assert.That(tiny, Is.GreaterThan(10_000), "an angle under 1e-30");
            Assert.That(exponentsReached, Is.GreaterThan(2_000), "almost every exponent a double has");
        });
    }

    /// <summary>
    /// And the cases where the reduction decides the answer: the angles a few last places from a multiple of
    /// a quarter turn, where almost nothing of the angle survives the reduction and the tangent is at its
    /// largest. All four quadrants have to be reached, since each one takes a different pair of signs out of
    /// the same two kernels.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void AngleArguments_ReachTheHardCasesTheReductionHas()
    {
        var besideAQuarterTurn = 0;
        var hugeTangent = 0;
        var quadrantsReached = 0;
        var quadrantSeen = new bool[4];
        for (var counter = 0L; counter < Sweep; counter++)
        {
            var angle = Arguments.ForAngle(counter);
            var size = angle < 0.0 ? -angle : angle;
            var (sine, cosine) = FMath.SinCos(angle);
            var sineSize = sine < 0.0 ? -sine : sine;
            var cosineSize = cosine < 0.0 ? -cosine : cosine;
            if (size > 1.0 && (sineSize < 1e-9 || cosineSize < 1e-9)) { besideAQuarterTurn++; }

            var tangent = FMath.Tan(angle);
            if (tangent > 1e9 || tangent < -1e9) { hugeTangent++; }

            var quadrant = (sine < 0.0 ? 2 : 0) + (cosine < 0.0 ? 1 : 0);
            if (!quadrantSeen[quadrant])
            {
                quadrantSeen[quadrant] = true;
                quadrantsReached++;
            }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Angles over {Sweep} arguments: {besideAQuarterTurn} within a billionth of a quarter turn, {hugeTangent} tangents over a billion, {quadrantsReached} of 4 quadrants"));

        Assert.Multiple(() =>
        {
            Assert.That(besideAQuarterTurn, Is.GreaterThan(1_000), "an angle beside a multiple of a quarter turn");
            Assert.That(hugeTangent, Is.GreaterThan(1_000), "a tangent over a billion");
            Assert.That(quadrantsReached, Is.EqualTo(4), "every quadrant");
        });
    }

    /// <summary>The same fold for the pair, whose two results both go in.</summary>
    private static void AssertSinCosFoldsTo(int count, ulong expected)
    {
        var fingerprint = OffsetBasis;
        for (var counter = 0L; counter < count; counter++)
        {
            var (sine, cosine) = FMath.SinCos(Arguments.ForAngle(counter));
            fingerprint = Fold(fingerprint, (ulong)BitConverter.DoubleToInt64Bits(sine));
            fingerprint = Fold(fingerprint, (ulong)BitConverter.DoubleToInt64Bits(cosine));
        }

        Assert.That(
            fingerprint,
            Is.EqualTo(expected),
            FormattableString.Invariant($"SinCos over {count} angles folded to 0x{fingerprint:X16}"));
    }

    private static void AssertFoldsTo(
        string name, int count, ulong expected, Func<long, double> argumentAt, Func<double, double> computed)
    {
        var fingerprint = OffsetBasis;
        for (var counter = 0L; counter < count; counter++)
        {
            fingerprint = Fold(fingerprint, (ulong)BitConverter.DoubleToInt64Bits(computed(argumentAt(counter))));
        }

        Assert.That(
            fingerprint,
            Is.EqualTo(expected),
            FormattableString.Invariant($"{name} over {count} arguments folded to 0x{fingerprint:X16}"));
    }

    /// <summary>The same fold for the power, whose arguments come in pairs.</summary>
    private static void AssertPowersFoldTo(int count, ulong expected)
    {
        var fingerprint = OffsetBasis;
        for (var counter = 0L; counter < count; counter++)
        {
            var (theBase, exponent) = Arguments.ForPower(counter);
            fingerprint = Fold(fingerprint, (ulong)BitConverter.DoubleToInt64Bits(FMath.Pow(theBase, exponent)));
        }

        Assert.That(
            fingerprint,
            Is.EqualTo(expected),
            FormattableString.Invariant($"Pow over {count} pairs folded to 0x{fingerprint:X16}"));
    }

    // FNV-1a's step, taken a 64-bit word at a time rather than a byte at a time. An xor and a multiply by an
    // odd number are both reversible, so two runs that differ in one result can never fold to the same
    // fingerprint, however many results follow.
    private static ulong Fold(ulong fingerprint, ulong word) => (fingerprint ^ word) * Prime;
}
