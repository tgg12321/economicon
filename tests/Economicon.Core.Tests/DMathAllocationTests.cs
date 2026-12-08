// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class DMathAllocationTests
{
    private const int WarmUpRuns = 1_000;
    private const int MeasuredRuns = 100_000;
    private const int LastRun = WarmUpRuns + MeasuredRuns - 1;

    private const long ATreasury = 1_000_000_000;

    private (long Abs, int Sign, long Min, long Max, long Clamp) _longResults;
    private (Fixed64 Abs, int Sign, Fixed64 Min, Fixed64 Max, Fixed64 Clamp) _fixedResults;

    private (long Floor, long Ceiling, long Round, long Truncate) _toLongResults;

    private (long Sum, long Difference, long Product, long Scaled) _moneyResults;

    private Fixed64 _root;

    private Fixed64 _exponential;

    private Fixed64 _logarithm;

    private Fixed64 _power;

    private Fixed64 _powerDecidedBySizeAlone;

    // The step that walks the whole range Exp answers over the measured runs, from its lowest argument to
    // within 47 million steps of its highest.
    private const long AStepAcrossExpsRange = 1_886_000L;

    private const long SmallestExponent = -98_242_467_570L;

    // The step that walks what Log accepts over the measured runs: the whole range divided by the run
    // count, each value then shifted down by a shift the run number picks. Walked linearly the values would
    // all share the top few magnitudes; this way all 63 leading-bit positions and all 64 table entries are
    // reached, which is every shift the mantissa can take and every entry it can land on.
    private const long AStepAcrossLogsRange = 91_321_419_388_853L;

    private const int TheMagnitudesLogAccepts = 62;

    // A rate clamped and compared for every entity in a tick cannot afford a byte: these functions pick one
    // of their arguments, and both a long and a Fixed64 travel by value, so nothing here touches the heap.
    [Test]
    public void TheLongFunctions_AfterWarmUp_AllocateNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, RunEveryLongFunction);

        Assert.That(allocated, Is.Zero);
        Assert.That(
            _longResults,
            Is.EqualTo((Abs: (long)LastRun, Sign: -1, Min: -LastRun, Max: (long)LastRun, Clamp: 0L)));
    }

    [Test]
    public void TheFixed64Functions_AfterWarmUp_AllocateNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, RunEveryFixed64Function);

        Assert.That(allocated, Is.Zero);
        Assert.That(
            _fixedResults,
            Is.EqualTo((
                Abs: Fixed64.FromRaw(LastRun),
                Sign: -1,
                Min: Fixed64.FromRaw(-LastRun),
                Max: Fixed64.FromRaw(LastRun),
                Clamp: Fixed64.Zero)));
    }

    // A price turned into a count of whole units runs as often as the picks above do, so it is held to the
    // same zero: all four are shifts and comparisons over a value that travels in a register.
    [Test]
    public void TheConversionsOutToLong_AfterWarmUp_AllocateNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, RunEveryConversionOutToLong);

        Assert.That(allocated, Is.Zero);

        // Every measured run holds a small negative fraction, so the four answers are the three such a value
        // can give and not one number four times: Floor goes down, Ceiling up, and Round and Truncate to zero.
        Assert.That(_toLongResults, Is.EqualTo((Floor: -1L, Ceiling: 0L, Round: 0L, Truncate: 0L)));
    }

    // A tax taken from every province and a price charged on every order, every tick. Scale reaches 128 bits
    // on the way to its answer, and an Int128 is a struct, so even that path stays on the stack.
    [Test]
    public void TheMoneyHelpers_AfterWarmUp_AllocateNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, RunEveryMoneyHelper);

        Assert.That(allocated, Is.Zero);

        // The last run's amount is odd, so halving it lands exactly between two minor units and the even
        // neighbour is the one above: 500,050,499.5 becomes 500,050,500.
        Assert.That(
            _moneyResults,
            Is.EqualTo((
                Sum: AmountFor(LastRun) + LastRun,
                Difference: ATreasury,
                Product: (long)LastRun * LastRun,
                Scaled: 500_050_500L)));
    }

    // A price or a distance taken as a root in a tick, as often as any pick above. The root runs a loop over
    // 64-bit words with a 128-bit value nowhere in it, so there is nothing for it to put on the heap.
    [Test]
    public void Sqrt_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, RunSqrt);

        Assert.That(allocated, Is.Zero);

        // Every run takes the root of a whole number, and all but the 318 perfect squares among them are
        // irrational, so the rounding at the end runs on almost every one and not only the loop. The last
        // run's is one of those: the root of 100,999 is 317.80339834558094..., whose nearest step is this
        // count, 317.80339834559708...
        Assert.That(_root, Is.EqualTo(Fixed64.FromRaw(1_364_955_202_452L)));
    }

    private void RunSqrt(int number) => _root = DMath.Sqrt((Fixed64)number);

    // Exp runs for every price that compounds or decays in a tick, so it is held to the same zero. Its two
    // tables are what could have allocated, and this test is why they are static readonly arrays: written
    // first as spans over collection literals, which read better, they handed out a fresh array on every
    // call - 144 bytes, which is what this measured.
    [Test]
    public void Exp_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, RunExp);

        Assert.That(allocated, Is.Zero);

        // The runs walk the whole range Exp answers, so every table entry and every shift the scaling takes
        // is reached. The last run's argument is 21.476681909..., near the top where the answer fills the
        // range, and its nearest step is this count.
        Assert.That(_exponential, Is.EqualTo(Fixed64.FromRaw(9_123_559_408_963_423_911L)));
    }

    private void RunExp(int number) =>
        _exponential = DMath.Exp(Fixed64.FromRaw(SmallestExponent + (number * AStepAcrossExpsRange)));

    // A price or a rate turned into a logarithm in a tick, as often as the exponential above. Its three
    // tables are what could have allocated, and they are static readonly fields for the reason Exp's two
    // are: a span over a collection literal of anything wider than a byte hands out a fresh array per call.
    [Test]
    public void Log_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, RunLog);

        Assert.That(allocated, Is.Zero);

        // The last run's value is 1,073,741,823.9999987, a few thousand steps below 2³⁰, and its
        // logarithm's nearest step is this count.
        Assert.That(_logarithm, Is.EqualTo(Fixed64.FromRaw(89_311_334_155L)));
    }

    private void RunLog(int number) => _logarithm = DMath.Log(AValueAcrossLogsRange(number));

    // A price raised to a power for every entity in a tick, so it is held to the same zero. It allocates if
    // either half it is built from does, and on top of that it reaches 128 bits of its own on the way to the
    // argument - and an Int128 is a struct, so even that path stays on the stack.
    [Test]
    public void Pow_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, RunPow);

        Assert.That(allocated, Is.Zero);

        // Both answers are kept, so a run shape that stopped reaching its branch would show up here rather
        // than leave the branch unmeasured. The last even run's base is 2,147,462,385.575..., which the
        // first power gives back unchanged; a half to the largest power there is is far under half a step,
        // so the branch that decides from the two sizes alone answers zero.
        Assert.That(_power, Is.EqualTo(Fixed64.FromRaw(9_223_280_715_435_375_295L)));
        Assert.That(_powerDecidedBySizeAlone, Is.EqualTo(Fixed64.Zero));
    }

    // The even runs walk the whole of what Pow answers - the base over the magnitudes Log's run walks, to
    // the first power, which reproduces the base and so drives the exponential over the whole range as
    // well, reaching every table entry on both sides. The odd ones take the branch that answers from the
    // sizes of the logarithm and the exponent alone, without forming their product: a base of a half needs
    // 32 bits for its logarithm's whole steps, and the largest exponent 63, which is past the 70 the branch
    // allows.
    private void RunPow(int number)
    {
        if ((number & 1) == 0)
        {
            _power = DMath.Pow(AValueAcrossLogsRange(number), Fixed64.One);
        }
        else
        {
            _powerDecidedBySizeAlone = DMath.Pow(Fixed64.FromRaw(1L << 31), Fixed64.MaxValue);
        }
    }

    private static Fixed64 AValueAcrossLogsRange(int number) =>
        Fixed64.FromRaw((((1 + (number * AStepAcrossLogsRange)) >> (number % TheMagnitudesLogAccepts)) | 1));

    private void RunEveryLongFunction(int number)
    {
        var negative = -(long)number;

        // The value is below the bounds from run 1 on, so the clamp returns the minimum it was given.
        _longResults = (
            DMath.Abs(negative),
            DMath.Sign(negative),
            DMath.Min(negative, number),
            DMath.Max(negative, number),
            DMath.Clamp(negative, 0L, number));
    }

    private void RunEveryFixed64Function(int number)
    {
        var negative = Fixed64.FromRaw(-(long)number);
        var positive = Fixed64.FromRaw(number);

        _fixedResults = (
            DMath.Abs(negative),
            DMath.Sign(negative),
            DMath.Min(negative, positive),
            DMath.Max(negative, positive),
            DMath.Clamp(negative, Fixed64.Zero, positive));
    }

    private void RunEveryConversionOutToLong(int number)
    {
        // A fraction well under half a whole number, so Floor and Ceiling disagree and Round takes the floor's
        // neighbour rather than the floor.
        var fraction = Fixed64.FromRaw(-(long)number);

        _toLongResults = (
            DMath.Floor(fraction),
            DMath.Ceiling(fraction),
            DMath.Round(fraction),
            DMath.Truncate(fraction));
    }

    private void RunEveryMoneyHelper(int number)
    {
        var amount = AmountFor(number);
        var half = Fixed64.FromRaw(1L << 31);

        _moneyResults = (
            DMath.Add(amount, number),
            DMath.Subtract(amount, number),
            DMath.Multiply(number, number),
            DMath.Scale(amount, half));
    }

    // A treasury the runs below add to, far enough from the ends that nothing here overflows.
    private static long AmountFor(int number) => ATreasury + number;
}
