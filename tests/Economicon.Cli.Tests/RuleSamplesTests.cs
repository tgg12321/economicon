// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The compiled rule against the plain reading of the same rule, over the 10,000 generated samples: every row
/// gets the same bits from the compiled rule, in a whole run and one row at a time, and a row on which the
/// plain reading throws is abandoned by the compiled rule at the same operation for the same reason. The
/// results and the failures fold to one fingerprint that every machine must reach.
/// </summary>
public class RuleSamplesTests
{
    // Enough of the set for the fast tier: every edge sample and a few hundred written rules.
    private const int SamplesInTheFastTier = 400;

    private const int Threads = 8;

    // The whole set's outcome, the same on every OS and CPU: Fixed64 and DMath are integer arithmetic. The
    // fingerprint was read off the compiled rules' own results, which is sound because the same test holds
    // every one of them equal to the plain reading's.
    internal const ulong RecordedFingerprint = 0x73AC_6E0B_C801_81A4;
    private const int RecordedRowsCompared = 59_779;
    private const int RecordedRowsThatFail = 23_133;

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

    // A compiled rule is made once at load and then evaluated by whichever threads a tick's work is split
    // over, so it may hold nothing a thread could change under another: every thread here evaluates the same
    // 10,000 compiled rules at the same time, each with buffers of its own, and gets what one thread gets.
    [Test]
    [Category("Slow")]
    public void Evaluate_EverySampleFromEightThreadsAtOnce_GivesEachThreadTheResultsAndFailuresOfOne()
    {
        var samples = Enumerable.Range(0, RuleSamples.Count).Select(RuleSamples.Create).ToArray();
        var rules = samples.Select(Compiled).ToArray();
        var alone = OutcomesOfEverySample(rules, samples);

        var together = OutcomesOnEachOfEightThreads(rules, samples);

        Assert.Multiple(() =>
        {
            Assert.That(alone, Has.Length.EqualTo(RecordedRowsCompared + RecordedRowsThatFail));
            Assert.That(
                together.Select(ofAThread => RowsThatDiffer(ofAThread, alone)),
                Is.All.Zero,
                "rows on which each of the eight threads got something other than one thread gets");
        });
    }

    private static int RowsThatDiffer(RuleRowOutcome[] rows, RuleRowOutcome[] expected) =>
        rows.Length == expected.Length ? rows.Zip(expected).Count(pair => pair.First != pair.Second) : int.MaxValue;

    private static RuleRowOutcome[][] OutcomesOnEachOfEightThreads(CompiledRule[] rules, RuleSample[] samples)
    {
        var outcomes = new RuleRowOutcome[Threads][];
        var threads = new Thread[Threads];

        // Every thread waits for the others, so all eight are inside the same rules at the same time.
        using var allReady = new Barrier(Threads);
        for (var number = 0; number < Threads; number++)
        {
            var mine = number;
            threads[mine] = new Thread(() =>
            {
                allReady.SignalAndWait();
                outcomes[mine] = OutcomesOfEverySample(rules, samples);
            });
        }

        Array.ForEach(threads, thread => thread.Start());
        Array.ForEach(threads, thread => thread.Join());
        return outcomes;
    }

    // Every row of every sample in order: its result, or why it has none and where.
    private static RuleRowOutcome[] OutcomesOfEverySample(CompiledRule[] rules, RuleSample[] samples)
    {
        var outcomes = new List<RuleRowOutcome>();
        for (var number = 0; number < rules.Length; number++)
        {
            var sample = samples[number];
            outcomes.AddRange(Evaluated(rules[number], new RuleSampleValues(sample.Columns), sample.Rows, sample.Rows));
        }

        return [.. outcomes];
    }

    private static CompiledRule Compiled(RuleSample sample)
    {
        Assert.That(RuleParser.TryParse(sample.Text, Start, out var tree, out _), Is.True, sample.Text);
        Assert.That(
            RuleChecker.TryCheckFormula(tree!, sample.Type, RuleSamples.Catalogue, out var rule, out _), Is.True, sample.Text);
        return RuleCompiler.Compile(rule!);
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
        var expected = Enumerable.Range(0, sample.Rows).Select(reference.OutcomeOf).ToArray();
        var values = new RuleSampleValues(sample.Columns);
        var compiled = RuleCompiler.Compile(rule);

        RuleRowOutcome[] inOneRun;
        RuleRowOutcome[] oneAtATime;
        try
        {
            inOneRun = Evaluated(compiled, values, sample.Rows, rowsARun: sample.Rows);
            oneAtATime = Evaluated(compiled, values, sample.Rows, rowsARun: 1);
        }
        catch (Exception failure) when (failure is OverflowException or DivideByZeroException or ArgumentOutOfRangeException)
        {
            return $"let {failure.GetType().Name} out of the evaluator: {failure.Message}";
        }

        Fold(inOneRun, outcome);
        if (!inOneRun.SequenceEqual(expected))
        {
            return $"gave [{string.Join(", ", inOneRun)}], and the plain reading gives [{string.Join(", ", expected)}]";
        }

        return inOneRun.SequenceEqual(oneAtATime)
            ? null
            : $"gave [{string.Join(", ", oneAtATime)}] one row at a time and [{string.Join(", ", inOneRun)}] in one run";
    }

    private static RuleRowOutcome[] Evaluated(CompiledRule rule, RuleSampleValues values, int rows, int rowsARun)
    {
        var results = new long[rows];
        var scratch = new long[rule.ScratchLength];
        var failures = new int[rows];
        for (var row = 0; row < rows; row += rowsARun)
        {
            rule.Evaluate(ref values, row, rowsARun, scratch, results.AsSpan(row), failures.AsSpan(row));
        }

        return [.. Enumerable.Range(0, rows).Select(row => OutcomeOf(rule, results[row], failures[row]))];
    }

    private static RuleRowOutcome OutcomeOf(CompiledRule rule, long result, int failure)
    {
        if (failure == 0)
        {
            return new RuleRowOutcome(result, RuleFailureKind.None, default);
        }

        var named = rule.FailureOf(failure);
        return new RuleRowOutcome(0, named.Kind, named.Position);
    }

    // Every row of the sample in order: the compiled rule's own result, or why the row has none.
    private static void Fold(RuleRowOutcome[] rows, Outcome outcome)
    {
        foreach (var row in rows)
        {
            outcome.Fingerprint = RuleSamples.Fold(outcome.Fingerprint, (int)row.Failure, row.Result);
            outcome.RowsCompared += row.Failure == RuleFailureKind.None ? 1 : 0;
            outcome.RowsThatFail += row.Failure == RuleFailureKind.None ? 0 : 1;
        }
    }

    private sealed class Outcome
    {
        public List<string> Faults { get; } = [];

        public ulong Fingerprint { get; set; } = RuleSamples.FingerprintStart;

        public int RowsCompared { get; set; }

        public int RowsThatFail { get; set; }
    }
}
