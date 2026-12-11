// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content.Tests;

/// <summary>A record nested in a record (<see cref="CrateDef"/>), holding a record again and one field.</summary>
internal sealed record ShelfDef
{
    public required PartDef Part { get; init; }

    public required string Label { get; init; }
}
