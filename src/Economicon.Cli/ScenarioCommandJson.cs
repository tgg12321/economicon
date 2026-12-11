// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>
/// One scripted command of a scenario file: the player slot it comes from, the tick it is submitted after,
/// its command type by <c>pack:name</c> and its payload as the bytes in hexadecimal.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record ScenarioCommandJson
{
    public int? Slot { get; init; }

    public int? AfterTick { get; init; }

    public string? Type { get; init; }

    public string? Payload { get; init; }
}
