// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.RegularExpressions;
using Economicon.Core;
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

    [Test]
    public void Trail_WrittenTwiceInOneProcess_IsTheSameBytes()
    {
        var first = BytesOfTheTrail();
        var second = BytesOfTheTrail();

        Assert.That(second, Is.EqualTo(first).And.Not.Empty);
    }

    // The test goal.md asks to run in the Windows CI job, where a line ending is the one the platform would
    // have chosen: over the reduced set, so the fast tier carries it on every push.
    [Test]
    public void Trail_HoldsNoCarriageReturn()
    {
        Assert.That(BytesOfTheTrail(), Has.None.EqualTo((byte)'\r'));
    }

    private static TestCaseData Case(string section, string[] rowsOrFailures) =>
        new TestCaseData(section, rowsOrFailures).SetArgDisplayNames(section);

    private static byte[] BytesOfTheTrail()
    {
        using var output = new MemoryStream();
        HashTrail.Write(output, EngineTrail.Sections(ReducedInputs, SampleLines));

        return output.ToArray();
    }

    private static string[] LinesOf(string section) =>
        Encoding.UTF8.GetString(BytesOfTheTrail())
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
