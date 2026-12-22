// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The kind of value a bound property of a view model holds, which tells a widget which reader to call for
/// it. Wider than <see cref="ColumnKind"/> on purpose: a table column holds one of three value kinds, while
/// a bound property can also hold truth or a whole list of rows. A table bound to a list property asks that
/// list's <see cref="RowSource"/> for its column kinds, so the two sets never have to be translated.
/// </summary>
public enum BoundKind
{
    /// <summary>Characters a widget lays out with a font, read as a span so no string is made.</summary>
    Text,

    /// <summary>A whole number: a count, a stock, an amount of money.</summary>
    Whole,

    /// <summary>A fixed-point number: a price, a rate, a ratio.</summary>
    FixedPoint,

    /// <summary>Yes or no: what a check box shows and what a widget shows or hides itself by.</summary>
    Truth,

    /// <summary>Rows a table reads cell by cell, held by a <see cref="RowSource"/>.</summary>
    Rows,
}
