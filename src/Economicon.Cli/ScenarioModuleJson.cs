// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>One module of a scenario file: its <c>pack:name</c> ID and its version as <c>1.2.3</c>.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record ScenarioModuleJson
{
    public string? Id { get; init; }

    public string? Version { get; init; }
}
