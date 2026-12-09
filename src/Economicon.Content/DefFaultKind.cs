// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What is wrong with one value in a def. One fault per fault: a field of the wrong type is never also
/// reported missing, and one faulty field never hides the next (goal.md, "Precise field errors").
/// </summary>
internal enum DefFaultKind
{
    /// <summary>The def names a field its def type does not have. Names match case-sensitively.</summary>
    UnknownField,

    /// <summary>
    /// The value is not of the field's kind: text where a number belongs, <c>null</c> anywhere, or text that
    /// breaks the <c>pack:name</c> rule in a reference field.
    /// </summary>
    WrongValueType,

    /// <summary>A field the def type requires is not in the def at all.</summary>
    MissingRequiredField,

    /// <summary>The number is malformed or no value of the field's type is near enough to hold it.</summary>
    BadNumber,
}
