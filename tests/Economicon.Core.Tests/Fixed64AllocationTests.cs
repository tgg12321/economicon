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

    private Fixed64 _negatedSum;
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
