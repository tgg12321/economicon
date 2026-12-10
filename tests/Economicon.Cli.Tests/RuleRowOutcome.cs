// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a rule gave for one row: its result, or why it has none and where the operation that failed is
/// written. A failed row's result is held as 0 and a row that did not fail has no place, so two outcomes are
/// equal exactly when they agree on everything that means something.
/// </summary>
internal readonly record struct RuleRowOutcome(long Result, RuleFailureKind Failure, RulePosition FailedAt)
{
    public override string ToString() =>
        Failure == RuleFailureKind.None
            ? FormattableString.Invariant($"{Result}")
            : FormattableString.Invariant($"{Failure} at column {FailedAt.Column}");
}
