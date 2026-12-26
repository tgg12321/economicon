// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class Fixed64AllocationTests
{
    private const int WarmUpRuns = 1_000;
    private const int MeasuredRuns = 100_000;
    private const int LastRun = WarmUpRuns + MeasuredRuns - 1;

    private int _charactersWritten;
    private Fixed64 _negatedSum;
    private Fixed64 _product;
    private Fixed64 _quotient;
    private (bool Below, int Order, bool Same, bool Equal, bool Different) _comparisons;

    // A price multiplied a million times a tick cannot afford a single byte: a Fixed64 is one long by value,
    // and every exact operation here returns another one without touching the heap.
    [Test]
    public void TheExactOperations_AfterWarmUp_AllocateNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, RunEveryExactOperation);

        Assert.That(allocated, Is.Zero);
        Assert.That(_negatedSum.Raw, Is.EqualTo(LastRun - (((long)LastRun << 32) * 2)));
        Assert.That(_comparisons, Is.EqualTo((Below: true, Order: -1, Same: false, Equal: false, Different: true)));
    }

    // The one operation the goal's budget is written for: a million of these a tick, so the 128-bit product,
    // the rounding and the range check must all stay on the stack.
    [Test]
    public void Multiply_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, MultiplyStepsByAWholeNumber);

        Assert.That(allocated, Is.Zero);

        // Steps times a whole number is exact, so the last run's product is the square of its number.
        Assert.That(_product.Raw, Is.EqualTo((long)LastRun * LastRun));
    }

    // A divide reaches 128 bits through UInt128.DivRem, which returns the quotient and the remainder as a
    // tuple of two structs: by value, so a rate applied all tick long still touches nothing on the heap.
    [Test]
    public void Divide_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, DivideStepsByThree);

        Assert.That(allocated, Is.Zero);

        // Three divides two numbers in three with a remainder, so the last run's quotient is a rounded one.
        Assert.That(
            _quotient.Raw, Is.EqualTo((long)Fixed64Reference.QuotientRoundedHalfToEven(LastRun, 3L << 32)));
    }

    // A table formats every visible cell every frame, so the text of a value has to be written into a
    // caller's buffer without a string: ToString allocates one, TryFormat must not.
    [Test]
    public void TryFormat_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, FormatStepsIntoABuffer);

        Assert.That(allocated, Is.Zero);
        Assert.That(_charactersWritten, Is.EqualTo(Fixed64.FromRaw(LastRun).ToString().Length));
    }

    // A price column rounds every visible cell to its places every frame, so the rounded writing has to
    // allocate nothing either: a format string or a table of powers would be a string or an array per call.
    [Test]
    public void TryFormat_AtFewerPlacesAfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, FormatStepsToTwoPlaces);

        Assert.That(allocated, Is.Zero);
        Assert.That(_charactersWritten, Is.EqualTo(TwoPlacesOf(LastRun).Length));
    }

    private static string TwoPlacesOf(long raw)
    {
        Span<char> text = stackalloc char[Fixed64.LongestText];
        _ = Fixed64.FromRaw(raw).TryFormat(text, out var written, 2);
        return text[..written].ToString();
    }

    private void FormatStepsToTwoPlaces(int number)
    {
        Span<char> text = stackalloc char[Fixed64.LongestText];
        _ = Fixed64.FromRaw(-number).TryFormat(text, out _, 2);
        _ = Fixed64.FromRaw(number).TryFormat(text, out _charactersWritten, 2);
    }

    private void FormatStepsIntoABuffer(int number)
    {
        Span<char> text = stackalloc char[Fixed64.LongestText];
        _ = Fixed64.FromRaw(-number).TryFormat(text, out _);
        _ = Fixed64.FromRaw(number).TryFormat(text, out _charactersWritten);
    }

    private void DivideStepsByThree(int number) => _quotient = Fixed64.FromRaw(number) / (Fixed64)3;

    private void MultiplyStepsByAWholeNumber(int number) =>
        _product = Fixed64.FromRaw(number) * (Fixed64)(long)number;

    private void RunEveryExactOperation(int number)
    {
        Fixed64 fromInt = number;
        var fromLong = (Fixed64)(long)number;
        var step = Fixed64.FromRaw(number);

        _negatedSum = -(fromInt + fromLong - step);
        _comparisons = (
            _negatedSum < step,
            _negatedSum.CompareTo(step),
            _negatedSum.Equals(step),
            _negatedSum == step,
            _negatedSum != step);
    }
}
