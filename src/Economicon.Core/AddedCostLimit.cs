// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// What a <see cref="BenchmarkScenario"/> may cost over the scenario named <paramref name="OfScenario"/>,
/// measured earlier in the same pass: its median may add at most <paramref name="PercentOfItsMedian"/>
/// percent of that median. It is how a scenario says "this is the same work with the diagnostics switched
/// on, and switching them on may cost a fifth of the tick": two medians of one pass on one machine, so the
/// allowance holds or fails whatever the machine's speed. Only the median is judged - the 99th percentile of
/// a difference swung from -1.2 to +7.4 ms over quiet passes of the engine's own pair, so an allowance on it
/// would fail runs that are only the machine (work/m1-jobs/questions.md, Q1).
/// </summary>
/// <param name="OfScenario">The <c>pack:name</c> of the scenario this one's cost is read against.</param>
/// <param name="PercentOfItsMedian">
/// The most this scenario's median may add to that median, in whole percent of it.
/// </param>
public sealed record AddedCostLimit(string OfScenario, int PercentOfItsMedian);
