// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ rules samples</c> prints: every one of <see cref="RuleSamples"/> compiled and evaluated by
/// this build, folded into one fingerprint. It holds nothing about the runtime, the machine or the time, so
/// every build on every machine prints the same bytes, and a build that prints others computes a rule
/// differently.
/// </summary>
internal sealed record RuleSamplesReport(int Samples, int Rows, int RowsThatFail, string Fingerprint)
{
    private static readonly RulePosition Start = new("samples", "rules", 1, 1);

    /// <summary>Compiles and evaluates every sample, in order, and folds every row in order.</summary>
    public static RuleSamplesReport OfEverySample()
    {
        var fingerprint = RuleSamples.FingerprintStart;
        var rows = 0;
        var rowsThatFail = 0;
        for (var number = 0; number < RuleSamples.Count; number++)
        {
            var sample = RuleSamples.Create(number);
            var rule = Compiled(sample);
            var values = new RuleSampleValues(sample.Columns);
            var results = new long[sample.Rows];
            var failures = new int[sample.Rows];
            rule.Evaluate(ref values, 0, sample.Rows, new long[rule.ScratchLength], results, failures);

            for (var row = 0; row < sample.Rows; row++)
            {
                // A failed row's result means nothing: why it failed is folded, and 0 for its result.
                var failed = failures[row] != 0;
                var kind = failed ? rule.FailureOf(failures[row]).Kind : RuleFailureKind.None;
                fingerprint = RuleSamples.Fold(fingerprint, (int)kind, failed ? 0 : results[row]);
                rowsThatFail += failed ? 1 : 0;
            }

            rows += sample.Rows;
        }

        return new RuleSamplesReport(
            RuleSamples.Count, rows, rowsThatFail, FormattableString.Invariant($"0x{fingerprint:X16}"));
    }

    public string AsText() => FormattableString.Invariant(
        $"{Samples} sample rules over {Rows} rows, {RowsThatFail} of them abandoned: fingerprint {Fingerprint}");

    // The samples are the engine's own, so one that does not compile is the set breaking.
    private static CompiledRule Compiled(RuleSample sample)
    {
        if (!RuleParser.TryParse(sample.Text, Start, out var tree, out var error))
        {
            throw new InvalidOperationException($"The sample rule '{sample.Text}' does not parse: {error.Message}");
        }

        if (!RuleChecker.TryCheckFormula(tree, sample.Type, RuleSamples.Catalogue, out var rule, out var errors))
        {
            throw new InvalidOperationException(
                $"The sample rule '{sample.Text}' is not a {sample.Type}: {errors[0].Message}");
        }

        return RuleCompiler.Compile(rule);
    }
}
