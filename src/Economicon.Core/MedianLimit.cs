// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// A limit a <see cref="BenchmarkScenario"/> puts on its own median: at most <paramref name="Percent"/>
/// percent of the median of the scenario named <paramref name="OfScenario"/>, measured earlier in the same
/// pass. It is how a scenario says "8 threads take at most half the time 1 thread takes": two medians of one
/// pass on one machine, so the limit holds or fails whatever the machine's speed.
/// </summary>
/// <param name="OfScenario">The <c>pack:name</c> of the scenario whose median this one is read against.</param>
/// <param name="Percent">The most this scenario's median may be, in whole percent of that median.</param>
public sealed record MedianLimit(string OfScenario, int Percent);
