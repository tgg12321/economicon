// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The rules that failed while a run's world ticked, bounded as the run's other lists are: how many distinct
/// failures it met, how many of them this page holds, how many the world had no room for, and how many rows
/// were abandoned in all. Every one the world held is in <c>report.json</c> whatever this page shows.
/// </summary>
/// <param name="Total">How many distinct rule failures the run met, held and dropped together.</param>
/// <param name="Limit">The most entries this page holds.</param>
/// <param name="Dropped">How many distinct failures the world had no room to hold.</param>
/// <param name="Rows">How many rows were abandoned over the whole run.</param>
/// <param name="Failed">The failures themselves, up to the limit, in the order the run first met them.</param>
internal sealed record RunRuleFailures(
    int Total, int Limit, long Dropped, long Rows, IReadOnlyList<FailedRule> Failed)
{
    /// <summary>A page of the failures a world's rules held, at most <paramref name="pageSize"/> of them.</summary>
    public static RunRuleFailures Of(WorldRules rules, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(rules);

        var listed = new List<FailedRule>(int.Min(rules.FailureCount, pageSize));
        for (var index = 0; index < rules.FailureCount && index < pageSize; index++)
        {
            listed.Add(FailedRule.Of(rules.GetFailure(index)));
        }

        return new RunRuleFailures(
            (int)(rules.FailureCount + rules.FailuresDropped), pageSize, rules.FailuresDropped,
            rules.RowsAbandoned, listed);
    }
}
