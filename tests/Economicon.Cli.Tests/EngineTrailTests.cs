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

    // Every operation Fixed64FingerprintTests folds except "to double", which writes a double and so has no
    // place in a trail two machines compare (goal.md, *Done when*, **Content**).
    private static readonly string[] Fixed64Operations =
    [
        "add", "subtract", "negate", "multiply", "divide", "from-long", "from-int", "compare", "equals",
        "equal", "not-equal", "less", "less-or-equal", "greater", "greater-or-equal", "text",
    ];

    private static readonly string[] TheFailuresTheseOperationsReach = ["overflow", "divide-by-zero"];

    private static readonly string[] NoValueAtAll = ["-"];

    // A value is 16 hex digits (raw bits), a small signed number (a comparison or a flag), a Fixed64's
    // invariant decimal text, or '-' where the operation failed. No form of a float or a double is among
    // them: nothing here can hold an exponent, a NaN or an infinity.
    private static readonly Regex AValueOfTheTrail = new(
        @"^(-|[0-9a-f]{16}|-?[0-9]+(?:\.[0-9]+)?)$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        TimeSpan.FromSeconds(5));

    [Test]
    public void Fixed64Section_HoldsEveryOperationTheFingerprintTestsFoldExceptTheOneGivingADouble()
    {
        var operations = LinesOf(Fixed64Section).Select(OperationOf).Distinct(StringComparer.Ordinal);

        Assert.That(operations, Is.EquivalentTo(Fixed64Operations));
    }

    [Test]
    public void Fixed64Section_GivesEachOperationItsSampleLinesAndOneFoldLineNamingTheInputCount()
    {
        var lines = LinesOf(Fixed64Section);

        Assert.Multiple(() =>
        {
            foreach (var operation in Fixed64Operations)
            {
                var ofTheOperation = lines
                    .Where(line => string.Equals(OperationOf(line), operation, StringComparison.Ordinal))
                    .ToArray();
                Assert.That(ofTheOperation, Has.Length.EqualTo(SampleLines + 1), operation);
                Assert.That(
                    ofTheOperation[^1],
                    Does.StartWith($"{Fixed64Section} {operation} fold {ReducedInputs} "),
                    operation);
            }
        });
    }

    // Proof that a failure is written as an outcome and never as a value: divide by zero and overflow both
    // happen inside this prefix, and the line that records one carries no number at all.
    [Test]
    public void Fixed64Section_WritesAFailureAsItsOutcomeWordAndNoValue()
    {
        var failed = SampleLinesOf(Fixed64Section)
            .Where(fields => !string.Equals(fields[^2], "ok", StringComparison.Ordinal))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(
                failed.Select(fields => fields[^2]).Distinct(StringComparer.Ordinal),
                Is.EquivalentTo(TheFailuresTheseOperationsReach));
            Assert.That(
                failed.Select(fields => fields[^1]).Distinct(StringComparer.Ordinal),
                Is.EqualTo(NoValueAtAll));
        });
    }

    [Test]
    public void Fixed64Section_WritesNoValueAFloatOrADoubleCouldHaveWritten()
    {
        var values = SampleLinesOf(Fixed64Section).Select(fields => fields[^1]);

        Assert.That(values.Where(value => !AValueOfTheTrail.IsMatch(value)), Is.Empty);
    }

    [Test]
    public void Fixed64Section_WrittenTwiceInOneProcess_IsTheSameBytes()
    {
        var first = BytesOfTheTrail();
        var second = BytesOfTheTrail();

        Assert.That(second, Is.EqualTo(first).And.Not.Empty);
    }

    [Test]
    public void Fixed64Section_HoldsNoCarriageReturn()
    {
        Assert.That(BytesOfTheTrail(), Has.None.EqualTo((byte)'\r'));
    }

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

    private static string OperationOf(string line) => line.Split(' ')[1];

    // The fields of every line of the section but its fold lines, which carry a count where a result's
    // outcome is.
    private static string[][] SampleLinesOf(string section) =>
        LinesOf(section)
            .Select(line => line.Split(' '))
            .Where(fields => !string.Equals(fields[2], "fold", StringComparison.Ordinal))
            .ToArray();
}
