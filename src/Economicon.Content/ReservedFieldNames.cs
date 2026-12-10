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

    /// <summary>
    /// <see cref="Type"/> as a def file's own bytes, so the loader can tell a def's type field from a field
    /// of its own without making a string of every field name it reads (progress.md, T10). Pinned to
    /// <see cref="Type"/> by a test, since the compiler cannot tie a UTF-8 literal to a string one.
    /// </summary>
    public static ReadOnlySpan<byte> TypeInBytes => "type"u8;

    /// <summary><see cref="Id"/> as a def file's own bytes, for the same reason.</summary>
    public static ReadOnlySpan<byte> IdInBytes => "id"u8;

    /// <summary>Every reserved name, for a message that has to list them.</summary>
    public static readonly ImmutableArray<string> All =
        [Type, Id, "parent", "add", "replace", "patch", "remove"];

    /// <summary>Whether a field name as a def file writes it is one of the reserved ones.</summary>
    public static bool Includes(string fieldName) => All.Contains(fieldName, StringComparer.Ordinal);
}
