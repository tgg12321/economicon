// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// How many decimal places a fixed-point value shows where it is written, rounded to the nearest and never
/// cut. A record of its own so the field holding it can be left out, which a column or a wording that shows
/// every place does: a def file has no optional number, only an optional record (<see cref="PixelsDef"/>).
/// </summary>
public sealed record PlacesDef
{
    /// <summary>How many places are shown, 0 to <see cref="Economicon.Core.Fixed64.MostPlaces"/>.</summary>
    public required long Shown { get; init; }
}
