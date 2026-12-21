// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The kind of value a table column holds. These are the value types a table lays out and formats, not
/// content a pack can add: a column of anything else is a column of text its source formats.
/// </summary>
public enum ColumnKind
{
    /// <summary>Characters the table lays out with a font, read as a span so no string is made.</summary>
    Text,

    /// <summary>A whole number: a count, a stock, an amount of money.</summary>
    Whole,

    /// <summary>A fixed-point number: a price, a rate, a ratio.</summary>
    FixedPoint,
}
