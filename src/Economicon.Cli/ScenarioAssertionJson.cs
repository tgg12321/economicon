// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>
/// One assertion of a scenario file: either <c>hash</c>, the world hash the run must reach, or <c>select</c>
/// with the <c>expected</c> value that query names must have. <c>tick</c> is the run's last tick when left out.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record ScenarioAssertionJson
{
    public string? Hash { get; init; }

    public string? Select { get; init; }

    /// <summary>
    /// The value the query names must have, of whatever JSON type the field has. Its kind is
    /// <see cref="JsonValueKind.Undefined"/> when the file left it out.
    /// </summary>
    public JsonElement Expected { get; init; }

    public int? Tick { get; init; }
}
