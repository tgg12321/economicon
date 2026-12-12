// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The group of the suite's state-query and watch scenarios: what one pass of the suite runs of them, and
/// what they share. Each is built in a file of its own (EngineSuite.LiveQuery.cs), as the suite's other
/// scenarios are, and the group is one line of <see cref="Scenarios"/>.
/// </summary>
public sealed partial class EngineSuite
{
    // The goal's ceiling for one query, whatever it was asked of: 100 ms from the call to the finished JSON
    // (work/m2-queries-watches/goal.md, *Performance*). A query is one operation rather than a tick of many,
    // so the three times a budget states are one number, as field-image's are: a pass of queries has nothing
    // a slowest-of-many would say that its median does not. A provisional budget may be tightened and never
    // loosened (goal.md, *Performance*).
    private static readonly TickBudget QueryBudget = new(
        Median: TimeSpan.FromMilliseconds(100),
        Percentile99: TimeSpan.FromMilliseconds(100),
        Maximum: TimeSpan.FromMilliseconds(100));

    // The queries and the watches, in the order one pass of the suite runs them. The watch pair comes
    // last and stays a pair: what the watched pass's median may add is read against the unwatched one
    // measured before it in the same run (ScenarioJudgement).
    private BenchmarkScenario[] QueryAndWatchScenarios() =>
        [LiveQueryScenario(), SnapshotQueryScenario(), .. this.WatchLoadPair()];

    // The whole of a store as a query: that shape has no constructor of its own, so it is written as a host
    // writes it on the command line and read back (StateQuery.Forms). The reason is thrown rather than
    // reported, because the store IDs the suite asks about are its own modules' and not a host's input: a
    // reason here is a bug in the scenario.
    private static StateQuery AStoreQueryOf(NamespacedId store)
    {
        var whyNot = StateQuery.ReasonItIsNotAQuery(store.ToString(), out var query);

        return whyNot is null
            ? query
            : throw new InvalidOperationException(
                FormattableString.Invariant($"'{store}' is not a state query: {whyNot}"));
    }
}
