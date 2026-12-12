// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>One field of a printed def, beside the place in a content file its value came from.</summary>
/// <param name="Path">
/// Where in the def the field sits, as its file writes it: a field of a nested record as
/// <c>measure.weight</c>, an item of a list as <c>steps[2]</c>.
/// </param>
/// <param name="Kind">What the field holds, as the engine's own printer names it.</param>
/// <param name="Value">
/// The value as text: a reference as the target's <c>pack:name</c>, a list as how many items it holds, a
/// nested record as nothing, because its parts follow under their own paths.
/// </param>
/// <param name="Pack">The pack the value was written in.</param>
/// <param name="File">The file of that pack, as the pack names it.</param>
/// <param name="Line">The line the value is written on, counting from 1.</param>
/// <param name="DenseId">
/// The dense ID of the def a reference field names, which is that def's slot: the number a world's state
/// points at that content by. Left out for every other kind of field.
/// </param>
internal sealed record FieldListed(
    string Path,
    string Kind,
    string Value,
    string Pack,
    string File,
    int Line,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? DenseId);
