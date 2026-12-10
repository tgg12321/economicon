// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// Why a number's decimal text could not be read. Every content error names its reason, so a modder is told
/// what is wrong with the number and not only that it is wrong.
/// </summary>
public enum NumberTextFault
{
    /// <summary>The text was read.</summary>
    None,

    /// <summary>There was no text at all.</summary>
    Empty,

    /// <summary>The text was a minus sign with no number after it.</summary>
    SignWithoutDigits,

    /// <summary>The text held a character a number cannot: a space, a letter, a second sign, a separator.</summary>
    UnexpectedCharacter,

    /// <summary>The text held more than one decimal point.</summary>
    MoreThanOnePoint,

    /// <summary>The decimal point had no digit before it: a number starts with a digit, so <c>.5</c> is <c>0.5</c>.</summary>
    NoDigitBeforeThePoint,

    /// <summary>The decimal point had no digit after it.</summary>
    NoDigitAfterThePoint,

    /// <summary>A number of more than one digit started with a zero.</summary>
    LeadingZero,

    /// <summary>The text was written as a power of ten, which a content file's numbers are not.</summary>
    ExponentNotAccepted,

    /// <summary>A whole-number field held a decimal point.</summary>
    PointInAWholeNumber,

    /// <summary>The text held more digits than <see cref="NumberText.MaxDigits"/>.</summary>
    TooManyDigits,

    /// <summary>The nearest value to the text is not one the field's type holds.</summary>
    OutOfRange,
}
