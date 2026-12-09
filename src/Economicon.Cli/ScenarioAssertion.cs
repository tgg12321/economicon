// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// One thing a scenario claims about the world it describes, as the file wrote it: either the world hash at a
/// tick, or the value a selector names at a tick. Exactly one of the two, the tick being the run's last when
/// the file leaves it out. T3 is what reads a selector and judges an assertion; this is what the file said.
/// </summary>
internal sealed record ScenarioAssertion(string? Hash, string? Select, JsonElement Expected, int? Tick);
