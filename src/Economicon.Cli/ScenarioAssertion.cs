// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// One thing a scenario claims about the world it describes: either the world hash at a tick, or the value a
/// query names at a tick. Exactly one of the two, with the tick the run's last where the file left it
/// out. The claim is checked as far as the file alone can - the query's form, the hash's digits, the tick
/// against the run's length - and the rest, which needs the world, is checked before the first tick.
/// </summary>
/// <param name="Hash">The world hash the run must reach, or null when the claim is about a selected value.</param>
/// <param name="Select">The state the claim is about, or null when the claim is about the world hash.</param>
/// <param name="Expected">
/// The value the query names must have, as the file wrote it; of kind <see cref="JsonValueKind.Undefined"/> for
/// a hash, which is its own expected value.
/// </param>
/// <param name="Tick">The tick the claim is about, the run's last where the file left it out.</param>
internal sealed record ScenarioAssertion(ulong? Hash, StateQuery? Select, JsonElement Expected, int Tick)
{
    /// <summary>What a report calls a claim about the world hash, where a value's claim carries its query.</summary>
    public const string HashQuery = "hash";
}
