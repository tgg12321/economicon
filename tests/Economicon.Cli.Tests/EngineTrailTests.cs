// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.RegularExpressions;
using Economicon.Core;
using Economicon.Core.Tests;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The engine's hash trail: the lines its sections write over the fixed input set, which CI compares byte for
/// byte between Windows, Linux, macOS and the native build. These run over a prefix of the input set, which
/// the fast tier can afford; the whole set is written by the verb's own slow tests.
/// </summary>
public class EngineTrailTests
{
    // A prefix of the full set. Every outcome kind the whole set reaches is reached inside the first 64
    // inputs of every row (progress.md, T1), so this has 16 times the margin it needs.
    private const int ReducedInputs = 1_024;

    private const int SampleLines = 128;

    private const string Fixed64Section = "engine:fixed64";

    private const string DMathSection = "engine:dmath";

    // Every operation Fixed64FingerprintTests folds except "to double", which writes a double and so has no
    // place in a trail two machines compare (goal.md, *Done when*, **Content**).
    private static readonly string[] Fixed64Operations =
    [
        "add", "subtract", "negate", "multiply", "divide", "from-long", "from-int", "compare", "equals",
        "equal", "not-equal", "less", "less-or-equal", "greater", "greater-or-equal", "text",
    ];

    // Every function Fixed64FingerprintTests folds, each of the five taking both a long and a Fixed64 keeping
    // its two rows: an overload that started picking the other argument would move one row and leave the
    // other where it was.
    private static readonly string[] DMathFunctions =
    [
        "abs-long", "abs-fixed64", "sign-long", "sign-fixed64", "min-long", "min-fixed64", "max-long",
        "max-fixed64", "clamp-long", "clamp-fixed64", "floor", "ceiling", "round", "truncate", "add-long",
        "subtract-long", "multiply-long", "scale", "sqrt", "exp", "log", "pow",
    ];

    private static readonly string[] NoValueAtAll = ["-"];

    // The trail over the reduced set, written once for the whole fixture. The reduced set is fixed, so every
    // test that only reads the trail reads the same bytes; building it per test put fifteen folds of the
    // reduced input set in the fast tier, and the fast tier is also run nested inside the full gate
    // (PublicApiGateTests), where a loaded CI runner measured one of them at 1.1 s against the 1 s limit
    // (progress.md, T4). Written under the invariant culture whatever the test touching it first has set.
    private static readonly byte[] TheTrail = BytesWrittenUnderTheInvariantCulture();

    // A value is 16 hex digits (raw bits), a small signed number (a comparison or a flag), a Fixed64's
    // invariant decimal text, or '-' where the operation failed. No form of a float or a double is among
    // them: nothing here can hold an exponent, a NaN or an infinity.
    private static readonly Regex AValueOfTheTrail = new(
        @"^(-|[0-9a-f]{16}|-?[0-9]+(?:\.[0-9]+)?)$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        TimeSpan.FromSeconds(5));

    /// <summary>The number sections and the rows each must hold.</summary>
    private static IEnumerable<TestCaseData> SectionRows()
    {
        yield return Case(Fixed64Section, Fixed64Operations);
        yield return Case(DMathSection, DMathFunctions);
    }

    /// <summary>
    /// The failures each section's rows reach inside the reduced input set. A section that reached one its
    /// rows cannot give, or missed one they do, would be as wrong as a result that moved.
    /// </summary>
    private static IEnumerable<TestCaseData> SectionFailures()
    {
        yield return Case(Fixed64Section, ["overflow", "divide-by-zero"]);
        yield return Case(DMathSection, ["overflow", "divide-by-zero", "refused"]);
    }

    private static IEnumerable<string> SectionNames()
    {
        yield return Fixed64Section;
        yield return DMathSection;
    }

    [TestCaseSource(nameof(SectionRows))]
    public void Section_HoldsEveryOperationTheFingerprintTestsFoldExceptTheOneGivingADouble(
        string section, string[] operations)
    {
        var written = LinesOf(section).Select(OperationOf).Distinct(StringComparer.Ordinal);

        Assert.That(written, Is.EquivalentTo(operations));
    }

    [TestCaseSource(nameof(SectionRows))]
    public void Section_GivesEachOperationItsSampleLinesAndOneFoldLineNamingTheInputCount(
        string section, string[] operations)
    {
        var lines = LinesOf(section);

        Assert.Multiple(() =>
        {
            foreach (var operation in operations)
            {
                var ofTheOperation = LinesOfTheOperation(lines, operation);
                Assert.That(ofTheOperation, Has.Length.EqualTo(SampleLines + 1), operation);
                Assert.That(
                    ofTheOperation[^1],
                    Does.StartWith($"{section} {operation} fold {ReducedInputs} "),
                    operation);
            }
        });
    }

    // Proof that a failure is written as an outcome and never as a value: every failure these rows give
    // happens inside this prefix, and the line that records one carries no number at all.
    [TestCaseSource(nameof(SectionFailures))]
    public void Section_WritesAFailureAsItsOutcomeWordAndNoValue(string section, string[] failures)
    {
        var failed = SampleLinesOf(section)
            .Where(fields => !string.Equals(fields[^2], "ok", StringComparison.Ordinal))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(
                failed.Select(fields => fields[^2]).Distinct(StringComparer.Ordinal),
                Is.EquivalentTo(failures));
            Assert.That(
                failed.Select(fields => fields[^1]).Distinct(StringComparer.Ordinal),
                Is.EqualTo(NoValueAtAll));
        });
    }

    [TestCaseSource(nameof(SectionNames))]
    public void Section_WritesNoValueAFloatOrADoubleCouldHaveWritten(string section)
    {
        var values = SampleLinesOf(section).Select(fields => fields[^1]);

        Assert.That(values.Where(value => !AValueOfTheTrail.IsMatch(value)), Is.Empty);
    }

    // What the trail is for: a CI log that says what moved. One operation's results taken one step off, and
    // the lines that differ are that operation's and name it, so the first differing line of the comparison
    // points at it and nothing else has to be read.
    [Test]
    public void Section_WithOneOperationsResultsMoved_DiffersOnlyInLinesNamingThatOperation()
    {
        const string Moved = "multiply";
        var rows = NumberRows.Fixed64Operations();

        var before = LinesWrittenBy(rows);
        var after = LinesWrittenBy(OneStepOff(rows, Moved));

        var differing = before.Zip(after).Where(pair => !string.Equals(pair.First, pair.Second, StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(after, Has.Length.EqualTo(before.Length));
            Assert.That(differing.Select(pair => OperationOf(pair.Second)).Distinct(StringComparer.Ordinal), Is.EqualTo(new[] { Moved }));
            Assert.That(FoldLinesDifferingBetween(before, after), Is.EqualTo(new[] { Moved }));
        });
    }

    // Two folds of the whole reduced set, so the slow tier: check.ps1 -Full and every CI job run it.
    [Test]
    [Category("Slow")]
    public void Trail_WrittenTwiceInOneProcess_IsTheSameBytes()
    {
        var first = BytesOfTheTrail();
        var second = BytesOfTheTrail();

        Assert.That(second, Is.EqualTo(first).And.Not.Empty);
    }

    // A machine's culture decides what a decimal point and the digits of a number look like, and the runners
    // CI uses are not all set to one culture. Every value the trail writes has to be the invariant one's.
    [TestCase("en-US")]
    [TestCase("de-DE")]
    [TestCase("tr-TR")]
    [Category("Slow")]
    public void Trail_UnderACulture_IsTheSameBytesAsUnderTheInvariantOne(string culture)
    {
        using var _ = new WhileTheCultureIs(culture);

        Assert.That(BytesOfTheTrail(), Is.EqualTo(TheTrail).And.Not.Empty);
    }

    // The three cases above cannot fail while the build runs with invariant globalization: every named
    // culture formats as the invariant one does (work/m1-rng-ids/questions.md, A6). This is the case with
    // teeth - a culture whose decimal separator and signs really differ, which is what a value formatted
    // through the current culture would show.
    [Test]
    [Category("Slow")]
    public void Trail_UnderACultureWhoseNumbersReadDifferently_IsTheSameBytesAsUnderTheInvariantOne()
    {
        using var _ = new WhileTheCultureIs(WhileTheCultureIs.WhereNumbersReadDifferently());

        Assert.That(BytesOfTheTrail(), Is.EqualTo(TheTrail).And.Not.Empty);
    }

    // The test goal.md asks to run in the Windows CI job, where a line ending is the one the platform would
    // have chosen: over the reduced set, so the fast tier carries it on every push.
    [Test]
    public void Trail_HoldsNoCarriageReturn()
    {
        Assert.That(TheTrail, Has.None.EqualTo((byte)'\r'));
    }

    /// <summary>
    /// The same rows with <paramref name="operation"/>'s results one step off: its last character flipped
    /// between '0' and '1', which changes every result it gives and leaves its failures the failures they
    /// were.
    /// </summary>
    private static TrailRow[] OneStepOff(TrailRow[] rows, string operation) =>
        rows.Select(row => string.Equals(row.Name, operation, StringComparison.Ordinal)
                ? row with { Run = (left, right, third) => LastCharacterFlipped(row.Run(left, right, third)) }
                : row)
            .ToArray();

    private static string LastCharacterFlipped(string value) =>
        string.Concat(value.AsSpan(0, value.Length - 1), value[^1] == '0' ? "1" : "0");

    private static string[] LinesWrittenBy(TrailRow[] rows)
    {
        using var output = new MemoryStream();
        HashTrail.Write(output, EngineTrail.SectionOf("fixed64", rows, ReducedInputs, SampleLines));

        return Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>The operations whose fold line - the one word covering every input - is not what it was.</summary>
    private static string[] FoldLinesDifferingBetween(string[] before, string[] after) =>
        before.Zip(after)
            .Where(pair => string.Equals(pair.First.Split(' ')[2], "fold", StringComparison.Ordinal))
            .Where(pair => !string.Equals(pair.First, pair.Second, StringComparison.Ordinal))
            .Select(pair => OperationOf(pair.Second))
            .ToArray();

    private static TestCaseData Case(string section, string[] rowsOrFailures) =>
        new TestCaseData(section, rowsOrFailures).SetArgDisplayNames(section);

    private static byte[] BytesWrittenUnderTheInvariantCulture()
    {
        using var _ = new WhileTheCultureIs(WhileTheCultureIs.Invariant);

        return BytesOfTheTrail();
    }

    private static byte[] BytesOfTheTrail()
    {
        using var output = new MemoryStream();
        HashTrail.Write(output, EngineTrail.Sections(ReducedInputs, SampleLines));

        return output.ToArray();
    }

    private static string[] LinesOf(string section) =>
        Encoding.UTF8.GetString(TheTrail)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith(section + " ", StringComparison.Ordinal))
            .ToArray();

    private static string[] LinesOfTheOperation(string[] lines, string operation) =>
        lines.Where(line => string.Equals(OperationOf(line), operation, StringComparison.Ordinal)).ToArray();

    private static string OperationOf(string line) => line.Split(' ')[1];

    // The fields of every line of the section but its fold lines, which carry a count where a result's
    // outcome is.
    private static string[][] SampleLinesOf(string section) =>
        LinesOf(section)
            .Select(line => line.Split(' '))
            .Where(fields => !string.Equals(fields[2], "fold", StringComparison.Ordinal))
            .ToArray();
}
