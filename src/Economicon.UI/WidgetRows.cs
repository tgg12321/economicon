// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The rows a widget whose content is rows shows, as a reader of the screen is told them: where the values
/// come from, the order the widget shows them in, and the run of that order its last layout laid out. A kind
/// that holds no rows answers <c>default</c>, whose <see cref="Source"/> is null.
/// </summary>
/// <remarks>
/// Nothing is copied here: the order is the widget's own buffer and the source is read cell by cell, so a
/// reader that wants a row past the visible ones costs the source's own read and no layout at all.
/// </remarks>
public readonly ref struct WidgetRows
{
    private readonly ReadOnlySpan<int> _decimalPlaces;

    /// <summary>The rows a widget shows.</summary>
    /// <param name="source">Where the cells read their values.</param>
    /// <param name="order">
    /// The source's row numbers in the order the widget shows them, every row and not only the visible ones.
    /// </param>
    /// <param name="firstLaidOut">The first place in <paramref name="order"/> the last layout laid out.</param>
    /// <param name="laidOut">How many places from there the last layout laid out.</param>
    /// <param name="decimalPlaces">
    /// How many decimal places each column's fixed-point cells show, in column order; a column this leaves
    /// out shows every place. Empty for a widget whose cells all show every place.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    public WidgetRows(
        RowSource source,
        ReadOnlySpan<int> order,
        int firstLaidOut,
        int laidOut,
        ReadOnlySpan<int> decimalPlaces = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(firstLaidOut);
        ArgumentOutOfRangeException.ThrowIfNegative(laidOut);

        Source = source;
        Order = order;
        FirstLaidOut = firstLaidOut;
        LaidOut = laidOut;
        _decimalPlaces = decimalPlaces;
    }

    /// <summary>
    /// How many decimal places a column's fixed-point cells show, or <see cref="Fixed64.EveryPlace"/> where
    /// the widget shows every place. A reader that formats a cell itself writes it to this many places, so
    /// what it reports is the text the cell on screen shows.
    /// </summary>
    /// <param name="column">A column of the rows.</param>
    public int PlacesOf(int column) =>
        column >= 0 && column < _decimalPlaces.Length ? _decimalPlaces[column] : Fixed64.EveryPlace;

    /// <summary>Where the cells read their values, or null for a kind whose content is not rows.</summary>
    public RowSource? Source { get; }

    /// <summary>The source's row numbers in the order the widget shows them.</summary>
    public ReadOnlySpan<int> Order { get; }

    /// <summary>The first place in <see cref="Order"/> the last layout laid out.</summary>
    public int FirstLaidOut { get; }

    /// <summary>How many places from <see cref="FirstLaidOut"/> the last layout laid out.</summary>
    public int LaidOut { get; }
}
