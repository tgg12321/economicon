// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>
/// A scenario file as JSON holds it. Every field is read as it may be absent and checked afterwards, so what
/// is missing is named as a missing field of this format and not as a .NET type's missing property; a field
/// this format does not have is refused here, by <see cref="JsonUnmappedMemberHandling.Disallow"/>, so a file
/// written for a later format cannot run silently without what it asked for.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record ScenarioJson
{
    /// <summary>Checked before the rest of the file is read, so a later format is refused as one.</summary>
    public int? FormatVersion { get; init; }

    public string? Name { get; init; }

    public ScenarioModuleJson[]? Modules { get; init; }

    /// <summary>The content packs the world is built from, each a path the scenario file's folder holds.</summary>
    public string[]? Packs { get; init; }

    public ulong? Seed { get; init; }

    public int? Ticks { get; init; }

    public int? Slots { get; init; }

    public ScenarioSettingsJson? Settings { get; init; }

    public ScenarioCommandJson[]? Commands { get; init; }

    public ScenarioAssertionJson[]? Assertions { get; init; }
}
