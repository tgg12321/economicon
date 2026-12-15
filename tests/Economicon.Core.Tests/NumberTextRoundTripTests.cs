// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// A <see cref="Fixed64"/> printed and read back is the same value, under any culture: the text is what
/// <c>econ</c>'s JSON carries and what a content file holds, so a value that could not survive the trip
/// would mean a saved or printed number no longer naming the step it came from. Ten places is the fewest
/// text that tells two steps apart (work/m1-fixed-math/questions.md, A30), which is what makes the trip
/// exact.
/// </summary>
public class NumberTextRoundTripTests
{
    // The generator the sweep draws from (Economicon.Cli.LoadGenerator), restated here: the test project does
    // not reference the CLI.
    private const ulong Multiplier = 6364136223846793005;
    private const ulong Increment = 1442695040888963407;

    // Fifty thousand counter values, each also shifted down a place, so the sweep reaches a hundred thousand
    // values of every magnitude from the whole range down to a single step.
    private const int CounterValues = 50_000;

    // A culture that writes a decimal comma, one that writes a point, and the one whose letter rules differ
    // most from the invariant ones: a parser that asked the culture would fail on the first.
    private static readonly string[] Cultures = [WhileTheCultureIs.Invariant, "en-US", "de-DE", "tr-TR"];

    [TestCaseSource(typeof(Fixed64Reference), nameof(Fixed64Reference.Raws))]
    public void TryParseFixed64_TheTextOfAnEdgeValue_IsThatValueAgain(long raw)
    {
        var read = NumberText.TryParseFixed64(Fixed64.FromRaw(raw).ToString(), out var value, out var fault);

        Assert.That(read, Is.True, FormattableString.Invariant($"fault {fault}"));
        Assert.That(value, Is.EqualTo(Fixed64.FromRaw(raw)));
    }

    // A hundred thousand values under four cultures is over a second of the gate between two TDD steps, and
    // what the fast tier needs of the trip - that it is exact at all, and under the invariant culture - the
    // edges above and the generated texts of NumberTextFixed64Tests already carry.
    [TestCaseSource(nameof(Cultures))]
    [Category("Slow")]
    public void TryParseFixed64_TheTextOfAHundredThousandValues_IsEveryOneOfThoseValuesAgain(string culture)
    {
        using var _ = new WhileTheCultureIs(culture);

        Assert.That(FirstValueThatDidNotSurviveItsText(), Is.Null);
    }

    private static string? FirstValueThatDidNotSurviveItsText()
    {
        foreach (var raw in Generated())
        {
            var text = Fixed64.FromRaw(raw).ToString();
            var read = NumberText.TryParseFixed64(text, out var value, out var fault);
            if (!read || value.Raw != raw)
            {
                return FormattableString.Invariant($"raw {raw} printed {text} and came back as {(read ? value.Raw : (long?)null)} (fault {fault})");
            }
        }

        return null;
    }

    private static IEnumerable<long> Generated()
    {
        foreach (var raw in Fixed64Reference.Raws)
        {
            yield return raw;
        }

        var state = 1UL;
        for (var value = 0; value < CounterValues; value++)
        {
            state = unchecked((state * Multiplier) + Increment);
            yield return unchecked((long)state);

            // Shifted by the value's own place in the sweep, so the magnitudes cover every power of two
            // rather than only the large ones a full 64-bit word almost always is.
            yield return unchecked((long)state) >> (value % 64);
        }
    }
}
