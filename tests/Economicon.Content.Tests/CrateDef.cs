// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content.Tests;

/// <summary>
/// A def type whose records nest: a record that holds a record of its own, and a list of those records, so
/// the schema is asked about every level of a def and not only about the def's own fields.
/// </summary>
internal sealed record CrateDef
{
    public required ShelfDef Shelf { get; init; }

    public required IReadOnlyList<ShelfDef> Shelves { get; init; }
}
