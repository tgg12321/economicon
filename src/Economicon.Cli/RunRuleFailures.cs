// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The rules that failed while a run's world ticked, bounded as the run's other lists are: how many distinct
/// failures it holds, how many of them this page holds, how often it had no room for one, and how many rows
/// were abandoned in all. Every one the world held is in <c>report.json</c> whatever this page shows.
/// </summary>
/// <param name="Total">How many distinct rule failures the world holds, which its room for them bounds.</param>
/// <param name="Limit">The most entries this page holds.</param>
/// <param name="Dropped">
/// How many times a failure was turned away for want of room, counted every time it happens, so a rule turned
/// away on every tick of a long run is counted on every one of them.
/// </param>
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
            rules.FailureCount, pageSize, rules.FailuresDropped, rules.RowsAbandoned, listed);
    }
}
