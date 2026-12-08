// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One scenario's paired medians, pair by pair in the order the pairs ran, which is what
/// <see cref="PairedComparison.Of"/> judges, and beside them what the build being judged measured in each of
/// those pairs, which is what the zero-byte rule and its own time budgets are read against
/// (<see cref="ScenarioComparison.Of"/>). Both lists are one entry a pair, in the same order.
/// </summary>
public sealed record ScenarioPairs(
    string Scenario, IReadOnlyList<MeasuredPair> Pairs, IReadOnlyList<ScenarioMeasurement> HeadRuns);
