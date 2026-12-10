// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// The field names no def type may declare, because the loader itself reads them off every entry of a def
/// file (questions.md, A5 of work/m3-defs-binding): the two that say what a def is, the one it inherits
/// from, and the four a pack adds, replaces, patches and removes with.
/// </summary>
internal static class ReservedFieldNames
{
    /// <summary>The field that names a def's type; the loader reads it to know which def type to bind.</summary>
    public const string Type = "type";

    /// <summary>The field that names a def's own ID; the loader reads it, and no def type declares it.</summary>
    public const string Id = "id";

    /// <summary>The field that names the def this one inherits from (<see cref="DefParents"/>).</summary>
    public const string Parent = "parent";

    /// <summary>
    /// <see cref="Type"/> as a def file's own bytes, so the loader can tell a def's type field from a field
    /// of its own without making a string of every field name it reads (progress.md, T10). Pinned to
    /// <see cref="Type"/> by a test, since the compiler cannot tie a UTF-8 literal to a string one.
    /// </summary>
    public static ReadOnlySpan<byte> TypeInBytes => "type"u8;

    /// <summary><see cref="Id"/> as a def file's own bytes, for the same reason.</summary>
    public static ReadOnlySpan<byte> IdInBytes => "id"u8;

    /// <summary><see cref="Parent"/> as a def file's own bytes, for the same reason.</summary>
    public static ReadOnlySpan<byte> ParentInBytes => "parent"u8;

    /// <summary>Every reserved name, for a message that has to list them.</summary>
    public static readonly ImmutableArray<string> All =
        [Type, Id, Parent, "add", "replace", "patch", "remove"];

    /// <summary>Whether a field name as a def type declares it is one of the reserved ones.</summary>
    public static bool Includes(string fieldName) => All.Contains(fieldName, StringComparer.Ordinal);

    /// <summary>
    /// Whether a member name as a def file wrote it is one the loader reads off the entry itself rather
    /// than one of the def type's own fields. By the file's bytes, because every entry of every def file is
    /// scanned for them and a string per member name is tens of thousands of strings a load.
    /// </summary>
    public static bool AreTheLoaders(ReadOnlySpan<byte> fieldName)
        => fieldName.SequenceEqual(TypeInBytes)
        || fieldName.SequenceEqual(IdInBytes)
        || fieldName.SequenceEqual(ParentInBytes)
        || fieldName.SequenceEqual("add"u8)
        || fieldName.SequenceEqual("replace"u8)
        || fieldName.SequenceEqual("patch"u8)
        || fieldName.SequenceEqual("remove"u8);
}
