// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The compiled rule against the plain reading of the same rule, over the 10,000 generated samples: every row
/// the reference can evaluate gets the same bits from the compiled rule, in a whole run and one row at a
/// time, and the results fold to one fingerprint that every machine must reach. A row on which an operation
/// fails is counted here and compared once the evaluator reports failures itself (T6).
/// </summary>
public class RuleSamplesTests
{
    // Enough of the set for the fast tier: every edge sample and a few hundred written rules.
    private const int SamplesInTheFastTier = 400;

    // What a failed row folds as, until the evaluator reports a failure of its own to fold.
    private const int FailedRow = 1;

    // The whole set's outcome, the same on every OS and CPU: Fixed64 and DMath are integer arithmetic. The
    // fingerprint was read off the compiled rules' own results, which is sound because the same test holds
    // every one of them equal to the plain reading's.
    private const ulong RecordedFingerprint = 0x7D54_62AE_5529_C7D9;
    private const int RecordedRowsCompared = 59_124;
    private const int RecordedRowsThatFail = 23_676;

    private static readonly RulePosition Start = new("samples", "rules", 1, 1);

    [Test]
    public void Create_TheSameNumberTwice_GivesTheSameRuleAndTheSameRows()
    {
        var first = RuleSamples.Create(4321);
        var second = RuleSamples.Create(4321);

        Assert.Multiple(() =>
        {
            Assert.That(second.Text, Is.EqualTo(first.Text));
            Assert.That(second.Columns.SelectMany(column => column), Is.EqualTo(first.Columns.SelectMany(column => column)));
        });
    }

    [Test]
    public void Create_ANumberOutsideTheSet_IsRefused()
    {
        Assert.That(() => RuleSamples.Create(RuleSamples.Count), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Evaluate_TheFirstSamples_GiveTheBitsThePlainReadingGives()
    {
        var outcome = Compare(SamplesInTheFastTier);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Faults, Is.Empty);

            // A set whose rows all failed, or never did, would not be reaching half of what it is for.
            Assert.That(outcome.RowsCompared, Is.GreaterThan(1000), "rows compared");
            Assert.That(outcome.RowsThatFail, Is.GreaterThan(1000), "rows on which an operation fails");
        });
    }

    [Test]
    [Category("Slow")]
    public void Evaluate_EverySample_GivesTheBitsThePlainReadingGivesAndFoldsToTheRecordedFingerprint()
    {
        var outcome = Compare(RuleSamples.Count);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Faults, Is.Empty);
            Assert.That(
                outcome.Fingerprint,
                Is.EqualTo(RecordedFingerprint),
                FormattableString.Invariant($"the samples folded to 0x{outcome.Fingerprint:X16}"));
            Assert.That(outcome.RowsCompared, Is.EqualTo(RecordedRowsCompared), "rows compared");
            Assert.That(outcome.RowsThatFail, Is.EqualTo(RecordedRowsThatFail), "rows on which an operation fails");
        });
    }

    private static Outcome Compare(int samples)
    {
        var outcome = new Outcome();
        for (var number = 0; number < samples; number++)
        {
            var sample = RuleSamples.Create(number);
            var fault = FaultIn(sample, outcome);

            // The first few that went wrong, each with its rule: enough to reproduce, not 10,000 lines.
            if (fault is not null && outcome.Faults.Count < 5)
            {
                outcome.Faults.Add($"sample {number} \"{sample.Text}\": {fault}");
            }
        }

        return outcome;
    }

    private static string? FaultIn(RuleSample sample, Outcome outcome)
    {
        if (!RuleParser.TryParse(sample.Text, Start, out var tree, out var error))
        {
            return $"did not parse: {error.Message}";
        }

        if (!RuleChecker.TryCheckFormula(tree, sample.Type, RuleSamples.Catalogue, out var rule, out var errors))
        {
            return $"is not a {sample.Type}: {errors[0].Message}";
        }

        var reference = new RuleReferenceEvaluator(rule, sample);
        var expected = Enumerable.Range(0, sample.Rows).Select(reference.ResultOf).ToArray();
        var rows = Enumerable.Range(0, sample.Rows).Where(row => expected[row] is not null).ToArray();
        var values = new RuleSampleValues([.. sample.Columns.Select(column => rows.Select(row => column[row]).ToImmutableArray())]);
        var compiled = RuleCompiler.Compile(rule);

        long[] results;
        long[] oneAtATime;
        try
        {
            results = Evaluated(compiled, values, rows.Length, rowsARun: rows.Length);
            oneAtATime = Evaluated(compiled, values, rows.Length, rowsARun: 1);
        }
        catch (Exception failure) when (failure is OverflowException or DivideByZeroException or ArgumentOutOfRangeException)
        {
            return $"threw {failure.GetType().Name} on rows the plain reading evaluates: {failure.Message}";
        }

        Fold(expected, results, outcome);
        if (!results.SequenceEqual(rows.Select(row => expected[row]!.Value)))
        {
            return $"gave [{string.Join(", ", results)}], and the plain reading gives [{string.Join(", ", rows.Select(row => expected[row]))}]";
        }

        return results.SequenceEqual(oneAtATime)
            ? null
            : $"gave [{string.Join(", ", oneAtATime)}] one row at a time and [{string.Join(", ", results)}] in one run";
    }

    private static long[] Evaluated(CompiledRule rule, RuleSampleValues values, int rows, int rowsARun)
    {
        var results = new long[rows];
        var scratch = new long[rule.ScratchLength];
        var failures = new int[rows];
        for (var row = 0; row < rows; row += rowsARun)
        {
            rule.Evaluate(ref values, row, rowsARun, scratch, results.AsSpan(row), failures.AsSpan(row));
        }

        return results;
    }

    // Every row of the sample in order: the compiled rule's own result, or the mark of a row that fails.
    private static void Fold(long?[] expected, long[] results, Outcome outcome)
    {
        var evaluated = 0;
        foreach (var result in expected)
        {
            outcome.Fingerprint = result is null
                ? RuleSamples.Fold(outcome.Fingerprint, FailedRow, 0)
                : RuleSamples.Fold(outcome.Fingerprint, 0, results[evaluated++]);
        }

        outcome.RowsCompared += evaluated;
        outcome.RowsThatFail += expected.Length - evaluated;
    }

    private sealed class Outcome
    {
        public List<string> Faults { get; } = [];

        public ulong Fingerprint { get; set; } = RuleSamples.FingerprintStart;

        public int RowsCompared { get; set; }

        public int RowsThatFail { get; set; }
    }
}
