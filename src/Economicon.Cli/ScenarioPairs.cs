// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One scenario's paired medians, pair by pair in the order the pairs ran, which is what
/// <see cref="PairedComparison.Of"/> judges.
/// </summary>
public sealed record ScenarioPairs(string Scenario, IReadOnlyList<MeasuredPair> Pairs);
