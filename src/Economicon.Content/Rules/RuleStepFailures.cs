// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;

namespace Economicon.Content;

/// <summary>
/// Where the step being run reports the rows it has no result for: the batch's failures, one element a row,
/// and the rows a failure of this step counts for.
/// </summary>
internal readonly ref struct RuleStepFailures
{
    private readonly Span<int> _failures;
    private readonly ReadOnlySpan<long> _reached;
    private readonly int _step;

    // 'failures' holds 0 for a row that has not failed. 'reached' is non-zero for the rows that reach the
    // step, or empty when every row does: a step on a side of 'and' or 'or' is computed for every row, and
    // counts only where stopping early gets to it.
    public RuleStepFailures(Span<int> failures, ReadOnlySpan<long> reached, int step)
    {
        _failures = failures;
        _reached = reached;
        _step = step;
    }

    // Steps run in the order the rule is evaluated, so the first failure a row records is the one a reader
    // going left to right meets first, and it is kept. Not inlined: a failure is the rare case, and the
    // loops stay small without it.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Report(int row, RuleFailureKind kind)
    {
        if (_failures[row] == 0 && (_reached.IsEmpty || _reached[row] != 0))
        {
            _failures[row] = CompiledRule.FailureCode(_step, kind);
        }
    }
}
