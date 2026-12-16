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

    // FNV-1a's step, taken a 64-bit word at a time rather than a byte at a time. An xor and a multiply by an
    // odd number are both reversible, so two runs that differ in one result can never fold to the same
    // fingerprint, however many results follow.
    private static ulong Fold(ulong fingerprint, ulong word) => (fingerprint ^ word) * Prime;
}
