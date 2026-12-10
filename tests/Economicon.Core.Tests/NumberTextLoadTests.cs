// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// What reading the numbers of one content load costs. The goal's <c>content-read</c> shape is 20,000 defs of
/// ten fields each, so one read of a pack turns 200,000 texts into numbers inside a 300 ms budget for the
/// whole read: this fixture measures the parser's share of it alone, and the scenario that measures the read
/// end to end is the benchmark's.
/// </summary>
[Category("Slow")]
[NonParallelizable]
public class NumberTextLoadTests
{
    private const int Numbers = 200_000;

    // A sanity bound, not the budget: the parser's share of a 300 ms read has to be a small part of it, and a
    // method that worked through a decimal digit at a time over a growing number would be orders over this.
    // The number measured on the owner's PC is in work/m3-defs-binding/progress.md.
    private static readonly TimeSpan FarInsideTheReadsBudget = TimeSpan.FromMilliseconds(500);

    [Test]
    public void TryParseFixed64_OverTheNumbersOfOneContentRead_TakesFarLessThanTheReadsBudget()
    {
        var texts = NumbersOfOneRead();
        var read = 0;

        // Generating the texts is not measured, as the benchmark scenario's content is not.
        var watch = Stopwatch.StartNew();
        foreach (var text in texts)
        {
            if (NumberText.TryParseFixed64(text, out _, out _))
            {
                read++;
            }
        }

        var taken = watch.Elapsed;
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"{Numbers} numbers read in {taken.TotalMilliseconds:F1} ms"));

        Assert.That(read, Is.EqualTo(Numbers));
        Assert.That(taken, Is.LessThan(FarInsideTheReadsBudget));
    }

    // The numbers a pack's fields hold: whole counts, prices and rates to a few places, and the occasional
    // long fraction a modder copies out of a printed value.
    private static string[] NumbersOfOneRead()
    {
        var texts = new string[Numbers];
        var state = 1UL;
        for (var number = 0; number < Numbers; number++)
        {
            state = unchecked((state * 6364136223846793005UL) + 1442695040888963407UL);
            var whole = (long)(state >> 40);
            var places = (int)(state % 11);
            texts[number] = places == 0
                ? whole.ToString(CultureInfo.InvariantCulture)
                : FormattableString.Invariant($"{whole}.{(state % 10_000_000_000UL).ToString("D10", CultureInfo.InvariantCulture)[..places]}");
        }

        return texts;
    }
}
