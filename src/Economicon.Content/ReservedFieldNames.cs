// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// The field names no def type may declare, so that a pack written today keeps loading when the features that
/// own them land (questions.md, A5 of work/m3-defs-binding): the two the loader reads off every def, the one
/// inheritance will read, and the four a pack will add, replace, patch and remove with.
/// </summary>
internal static class ReservedFieldNames
{
    /// <summary>The field that names a def's type; the loader reads it to know which def type to bind.</summary>
    public const string Type = "type";

    /// <summary>The field that names a def's own ID; the loader reads it, and no def type declares it.</summary>
    public const string Id = "id";

    /// <summary>Every reserved name, for a message that has to list them.</summary>
    public static readonly ImmutableArray<string> All =
        [Type, Id, "parent", "add", "replace", "patch", "remove"];

    /// <summary>Whether a field name as a def file writes it is one of the reserved ones.</summary>
    public static bool Includes(string fieldName) => All.Contains(fieldName, StringComparer.Ordinal);
}
