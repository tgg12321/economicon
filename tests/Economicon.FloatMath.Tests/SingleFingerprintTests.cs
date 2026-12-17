// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The same-bits check for the <c>float</c> functions: each one run over one fixed set of a million
/// generated arguments, the bits of every result folded into one 64-bit fingerprint, and that fingerprint
/// compared with a constant. CI runs this on Windows x64, Linux x64 and macOS ARM64, so a result that differs
/// by one step on one machine turns that function's row red on that machine alone. A sample of the same
/// arguments folds in the fast tier, so a change of answer shows up between two steps of work rather than
/// only on CI.
/// </summary>
public class SingleFingerprintTests
{
    private const int Sample = 1_000;

    private const int Sweep = 1_000_000;

    // FNV-1a's 64-bit offset basis and prime.
    private const ulong OffsetBasis = 14695981039346656037UL;

    private const ulong Prime = 1099511628211UL;

    [Test]
    public void Exp_OverASampleOfArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Exp", Sample, 0xE107_D65F_6F78_3FE1, SingleArguments.ForExponential, FMath.Exp);

    [Test]
    public void Log_OverASampleOfArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Log", Sample, 0x669A_5DCC_888D_EC34, SingleArguments.ForLogarithm, FMath.Log);

    [Test]
    public void Log10_OverASampleOfArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Log10", Sample, 0x5767_7D53_9603_4D77, SingleArguments.ForLogarithm, FMath.Log10);

    [Test]
    public void Pow_OverASampleOfPairs_FoldsToItsRecordedFingerprint() =>
        AssertPowersFoldTo(Sample, 0x26E5_7FF4_913D_FA97);

    [Test]
    public void Sin_OverASampleOfAngles_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Sin", Sample, 0x6B28_F6E5_BEF0_AD60, SingleArguments.ForAngle, FMath.Sin);

    [Test]
    public void Cos_OverASampleOfAngles_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Cos", Sample, 0x6115_7F37_28AE_01D3, SingleArguments.ForAngle, FMath.Cos);

    [Test]
    public void Acos_OverASampleOfArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Acos", Sample, 0x1150_5CE5_15AF_238C, SingleArguments.ForUnitRange, FMath.Acos);

    [Test]
    [Category("Slow")]
    public void Exp_OverAMillionArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Exp", Sweep, 0x2681_501C_66CB_DF7F, SingleArguments.ForExponential, FMath.Exp);

    [Test]
    [Category("Slow")]
    public void Log_OverAMillionArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Log", Sweep, 0x6440_300E_D83F_FE09, SingleArguments.ForLogarithm, FMath.Log);

    [Test]
    [Category("Slow")]
    public void Log10_OverAMillionArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Log10", Sweep, 0x45C5_6D3D_A033_1FF1, SingleArguments.ForLogarithm, FMath.Log10);

    [Test]
    [Category("Slow")]
    public void Pow_OverAMillionPairs_FoldsToItsRecordedFingerprint() =>
        AssertPowersFoldTo(Sweep, 0x5252_D149_D351_99C8);

    [Test]
    [Category("Slow")]
    public void Sin_OverAMillionAngles_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Sin", Sweep, 0xEA8D_9844_42BD_CC51, SingleArguments.ForAngle, FMath.Sin);

    [Test]
    [Category("Slow")]
    public void Cos_OverAMillionAngles_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Cos", Sweep, 0x180E_BEE8_6CD7_C89D, SingleArguments.ForAngle, FMath.Cos);

    [Test]
    [Category("Slow")]
    public void Acos_OverAMillionArguments_FoldsToItsRecordedFingerprint() =>
        AssertFoldsTo("Acos", Sweep, 0x36E0_6FFB_0E53_136A, SingleArguments.ForUnitRange, FMath.Acos);

    /// <summary>
    /// What the fingerprint above is taken over, so the row is known to cover every kind of result the
    /// exponential gives a float: one within a rounding of the largest float, a zero one, the subnormal
    /// results between them, and ordinary results either side of one.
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
            var result = FMath.Exp(SingleArguments.ForExponential(counter));
            if (result > 3.4e38f) { nearTheLargest++; }

            if (result == 0.0f) { zero++; }
            else if (result < 1.1754944e-38f) { subnormal++; }
            else if (result > 1.0f) { aboveOne++; }
            else if (result < 1.0f) { belowOne++; }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Single Exp over {Sweep} arguments: {nearTheLargest} within a rounding of the largest float, {zero} zero, {subnormal} subnormal, {aboveOne} above one, {belowOne} below one"));

        // The floors sit far under the counts measured over this set (15,621 within a rounding of the largest float, 69,817 zero, 177,881 subnormal, 366,673 above one,
        // 301,259 below one) and far over an accident.
        Assert.Multiple(() =>
        {
            Assert.That(nearTheLargest, Is.GreaterThan(100), "a result within a rounding of the largest float");
            Assert.That(zero, Is.GreaterThan(10_000), "a result rounded to zero");
            Assert.That(subnormal, Is.GreaterThan(10_000), "a subnormal result");
            Assert.That(aboveOne, Is.GreaterThan(10_000), "a result above one");
            Assert.That(belowOne, Is.GreaterThan(10_000), "a result below one");
        });
    }

    /// <summary>
    /// The same for the logarithms: their row has to fold the arguments where the parts of the answer cancel
    /// (just either side of one), the subnormal arguments whose mantissa has to be scaled up first, and both
    /// ends of what a float holds.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void LogarithmArguments_ReachTheHardCasesTheLogarithmsHave()
    {
        var nearOne = 0;
        var subnormal = 0;
        var nearTheLargest = 0;
        var belowOne = 0;
        var aboveOne = 0;
        for (var counter = 0L; counter < Sweep; counter++)
        {
            var argument = SingleArguments.ForLogarithm(counter);
            if (argument > 0.99f && argument < 1.01f) { nearOne++; }

            if (argument < 1.1754944e-38f) { subnormal++; }
            else if (argument > 1e38f) { nearTheLargest++; }
            else if (argument < 1.0f) { belowOne++; }
            else if (argument > 1.0f) { aboveOne++; }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Single Log over {Sweep} arguments: {nearOne} beside one, {subnormal} subnormal, {nearTheLargest} within a doubling of the largest float, {belowOne} below one, {aboveOne} above one"));

        // The floors sit far under the counts measured over this set (185,511 beside one, 150,472 subnormal, 10,463 within a doubling of the largest float, 372,188 below
        // one, 402,872 above one) and far over an accident.
        Assert.Multiple(() =>
        {
            Assert.That(nearOne, Is.GreaterThan(10_000), "an argument beside one");
            Assert.That(subnormal, Is.GreaterThan(10_000), "a subnormal argument");
            Assert.That(nearTheLargest, Is.GreaterThan(1_000), "an argument near the largest float");
            Assert.That(belowOne, Is.GreaterThan(10_000), "an argument below one");
            Assert.That(aboveOne, Is.GreaterThan(10_000), "an argument above one");
        });
    }

    /// <summary>
    /// The same for the power: its row has to fold the negative bases with a whole exponent, the subnormal
    /// results beside a power of two, and the pairs whose true value is past either end of what a float
    /// holds, since those are the pairs where a sign or a rounding can go wrong on its own.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void PowerPairs_ReachEveryKindOfPairThePowerTakes()
    {
        var negativeBase = 0;
        var subnormalResult = 0;
        var infinite = 0;
        var zero = 0;
        var ordinary = 0;
        for (var counter = 0L; counter < Sweep; counter++)
        {
            var (theBase, exponent) = SingleArguments.ForPower(counter);
            if (theBase < 0.0f) { negativeBase++; }

            var result = FMath.Pow(theBase, exponent);
            if (float.IsInfinity(result)) { infinite++; }
            else if (result == 0.0f) { zero++; }
            else if (float.Abs(result) < 1.1754944e-38f) { subnormalResult++; }
            else { ordinary++; }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Single Pow over {Sweep} pairs: {negativeBase} negative bases, {subnormalResult} subnormal results, {infinite} infinite, {zero} zero, {ordinary} ordinary"));

        // The floors sit far under the counts measured over this set (156,899 negative bases, 125,440 subnormal results, 85,941 infinite, 48,053 zero, 740,566 ordinary) and far over an accident.
        Assert.Multiple(() =>
        {
            Assert.That(negativeBase, Is.GreaterThan(10_000), "a negative base with a whole exponent");
            Assert.That(subnormalResult, Is.GreaterThan(10_000), "a subnormal result");
            Assert.That(infinite, Is.GreaterThan(10_000), "a result past the largest float");
            Assert.That(zero, Is.GreaterThan(10_000), "a result under the smallest float above zero");
            Assert.That(ordinary, Is.GreaterThan(10_000), "an ordinary result");
        });
    }

    /// <summary>
    /// The same for the angles: their row has to fold every size a float holds, from the subnormal angles up
    /// to the largest finite one, and the angles within a few last places of a multiple of a quarter turn,
    /// where the reduction has the least left to work with.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void AngleArguments_ReachEverySizeAFloatHolds()
    {
        var subnormal = 0;
        var tiny = 0;
        var withinAFewTurns = 0;
        var large = 0;
        var nearTheLargest = 0;
        for (var counter = 0L; counter < Sweep; counter++)
        {
            var size = float.Abs(SingleArguments.ForAngle(counter));
            if (size < 1.1754944e-38f && size > 0.0f) { subnormal++; }
            else if (size < 1e-20f) { tiny++; }
            else if (size < 25.2f) { withinAFewTurns++; }
            else if (size > 1e30f) { nearTheLargest++; }
            else { large++; }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Single Sin over {Sweep} angles: {subnormal} subnormal, {tiny} tiny, {withinAFewTurns} within a few turns, {large} larger, {nearTheLargest} above ten to the thirty"));

        // The floors sit far under the counts measured over this set (70,309 subnormal, 81,510 tiny, 585,427 within a few turns, 220,017 larger, 42,737 above ten to the
        // thirty) and far over an accident.
        Assert.Multiple(() =>
        {
            Assert.That(subnormal, Is.GreaterThan(10_000), "a subnormal angle");
            Assert.That(tiny, Is.GreaterThan(10_000), "a tiny angle");
            Assert.That(withinAFewTurns, Is.GreaterThan(10_000), "an angle within a few turns of zero");
            Assert.That(large, Is.GreaterThan(10_000), "a larger angle");
            Assert.That(nearTheLargest, Is.GreaterThan(10_000), "an angle near the largest float");
        });
    }

    /// <summary>
    /// The same for the arc cosine: its row has to fold the arguments within a few last places of the ends
    /// of the domain, where a last place of the argument is thousands of last places of the answer, the
    /// subnormal arguments, and the ordinary ones either side of zero.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void UnitRangeArguments_ReachTheHardCasesTheArcCosineHas()
    {
        var besideTheEnds = 0;
        var subnormal = 0;
        var negative = 0;
        var positive = 0;
        for (var counter = 0L; counter < Sweep; counter++)
        {
            var argument = SingleArguments.ForUnitRange(counter);
            var size = float.Abs(argument);
            if (size > 0.9999990f) { besideTheEnds++; }

            if (size < 1.1754944e-38f && size > 0.0f) { subnormal++; }
            else if (argument < 0.0f) { negative++; }
            else if (argument > 0.0f) { positive++; }
        }

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Single Acos over {Sweep} arguments: {besideTheEnds} beside the ends of the domain, {subnormal} subnormal, {negative} negative, {positive} positive"));

        // The floors sit far under the counts measured over this set (199,965 beside the ends of the domain, 78,369 subnormal, 429,153 negative, 476,576 positive) and far over an accident.
        Assert.Multiple(() =>
        {
            Assert.That(besideTheEnds, Is.GreaterThan(10_000), "an argument beside an end of the domain");
            Assert.That(subnormal, Is.GreaterThan(10_000), "a subnormal argument");
            Assert.That(negative, Is.GreaterThan(10_000), "a negative argument");
            Assert.That(positive, Is.GreaterThan(10_000), "a positive argument");
        });
    }

    private static void AssertFoldsTo(
        string name, int count, ulong expected, Func<long, float> argumentAt, Func<float, float> computed)
    {
        var fingerprint = OffsetBasis;
        for (var counter = 0L; counter < count; counter++)
        {
            fingerprint = Fold(
                fingerprint, (uint)BitConverter.SingleToInt32Bits(computed(argumentAt(counter))));
        }

        Assert.That(
            fingerprint,
            Is.EqualTo(expected),
            FormattableString.Invariant($"Single {name} over {count} arguments folded to 0x{fingerprint:X16}"));
    }

    /// <summary>The same fold for the power, whose arguments come in pairs.</summary>
    private static void AssertPowersFoldTo(int count, ulong expected)
    {
        var fingerprint = OffsetBasis;
        for (var counter = 0L; counter < count; counter++)
        {
            var (theBase, exponent) = SingleArguments.ForPower(counter);
            fingerprint = Fold(
                fingerprint, (uint)BitConverter.SingleToInt32Bits(FMath.Pow(theBase, exponent)));
        }

        Assert.That(
            fingerprint,
            Is.EqualTo(expected),
            FormattableString.Invariant($"Single Pow over {count} pairs folded to 0x{fingerprint:X16}"));
    }

    // FNV-1a's step, taken a 32-bit result at a time. An xor and a multiply by an odd number are both
    // reversible, so two runs that differ in one result can never fold to the same fingerprint, however many
    // results follow.
    private static ulong Fold(ulong fingerprint, ulong word) => (fingerprint ^ word) * Prime;
}
