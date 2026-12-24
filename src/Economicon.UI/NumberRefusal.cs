// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Why the text in a number field is not a number the field may hold. What was typed stays in the field
/// whatever this says: the player is told the number is refused and keeps his place in it.
/// </summary>
public enum NumberRefusal
{
    /// <summary>The text reads as a number the field's range holds.</summary>
    None,

    /// <summary>
    /// The text is not a number at all: a letter, a second sign, a point in a count, a sign with no digits
    /// behind it yet, or an empty field, which holds no number either.
    /// </summary>
    NotANumber,

    /// <summary>The text is a number, but past the lowest or the highest value its own type holds.</summary>
    PastWhatItsTypeHolds,

    /// <summary>The number is under the lowest value the field's range allows.</summary>
    BelowTheLowest,

    /// <summary>The number is over the highest value the field's range allows.</summary>
    AboveTheHighest,
}
