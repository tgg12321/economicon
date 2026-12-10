// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class NumberTextAllocationTests
{
    private const int WarmUpRuns = 1_000;
    private const int MeasuredRuns = 100_000;

    // Texts of every shape one def's fields hold: a whole number, both signs, a rate, a printed value and a
    // fraction whose digits run far past the places a step can tell apart.
    private static readonly string[] Texts =
    [
        "0",
        "-1",
        "12345",
        "0.1",
        "-267242409.5288888889",
        "2147483647.9999999998",
        "0.000000000116415321826934814453125",
    ];

    private long _steps;
    private long _counts;

    // Two hundred thousand numbers in one content read (the goal's content-read shape), inside a 300 ms
    // budget: a parser that put one string or one array on the heap per number would hand the collector
    // hundreds of thousands of objects in that window. Every digit it reads lives on the stack.
    [Test]
    public void TryParseFixed64_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, ReadOneText);

        Assert.That(allocated, Is.Zero);
        Assert.That(_steps, Is.Not.Zero);
    }

    [Test]
    public void TryParseWhole_AfterWarmUp_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, ReadOneWholeNumber);

        Assert.That(_counts, Is.Positive);
        Assert.That(allocated, Is.Zero);
    }

    private void ReadOneText(int run)
    {
        if (NumberText.TryParseFixed64(Texts[run % Texts.Length], out var value, out _))
        {
            _steps += value.Raw;
        }
    }

    // A text a whole-number field takes and one it refuses, so the refusal path is measured too: a fault that
    // carried a message built where it was found would allocate on every bad field in a pack.
    private void ReadOneWholeNumber(int run)
    {
        if (NumberText.TryParseWhole(run % 2 == 0 ? "12345" : "0.1", out var value, out _))
        {
            _counts += value;
        }
    }
}
