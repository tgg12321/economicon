// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// How many columns each row of a bound value holds (<see cref="BoundValueDef.Columns"/>). A record of its
/// own so the field holding it can be left out, which every value that holds no rows does: a def file has no
/// optional number, only an optional record (<see cref="PixelsDef"/>).
/// </summary>
public sealed record ColumnCountDef
{
    /// <summary>How many columns each of the rows holds.</summary>
    public required long Count { get; init; }
}
