// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The engine errors a run met, as its printed summary says it: how many there were and a page of them.
/// Bounded by the same rule as the claims (.claude/rules/visibility.md); <c>report.json</c> beside it holds
/// every error. One <c>econ run</c> meets at most one, because the tick a system threw on is the run's last;
/// a sweep of many worlds (T9) is where the page is what a reader sees.
/// </summary>
internal sealed record RunErrors(int Total, IReadOnlyList<RunError> Listed)
{
    /// <summary>The errors met, with at most <paramref name="pageSize"/> of them listed.</summary>
    public static RunErrors Of(IReadOnlyList<RunError> met, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(met);

        return new(met.Count, [.. met.Take(pageSize)]);
    }
}
