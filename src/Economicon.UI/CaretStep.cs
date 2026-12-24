// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One move the caret makes inside the text a field holds (<see cref="EditableText.Move"/>). Every one of
/// them lands on a character boundary, never inside a character made of several UTF-16 units and never
/// between a character and a combining mark of its own.
/// </summary>
public enum CaretStep
{
    /// <summary>One character left.</summary>
    Left,

    /// <summary>One character right.</summary>
    Right,

    /// <summary>To the start of the word before the caret, which is Control and the left arrow.</summary>
    WordLeft,

    /// <summary>To the start of the word after it, which is Control and the right arrow.</summary>
    WordRight,

    /// <summary>To the start of the text, which is Home.</summary>
    ToTheStart,

    /// <summary>To the end of the text, which is End.</summary>
    ToTheEnd,
}
