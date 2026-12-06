// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What an earlier good run of one benchmark scenario on one machine cost: the three stored times a later
/// run is judged against (work/m1-measurement/progress.md, T1: each one the median of five runs' own number).
/// </summary>
public sealed record ScenarioBaseline(
    long MedianNanoseconds, long Percentile99Nanoseconds, long MaximumNanoseconds);
