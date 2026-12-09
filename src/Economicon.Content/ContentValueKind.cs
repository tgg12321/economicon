// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>What one value in a content file is.</summary>
public enum ContentValueKind
{
    /// <summary>No value: the kind of the default <see cref="ContentValue"/>.</summary>
    None = 0,

    /// <summary>
    /// A value with named members, written in braces: its children are those members, in the order the file
    /// writes them.
    /// </summary>
    Record = 1,

    /// <summary>An array. Its children are its items, in the order the file writes them.</summary>
    Array = 2,

    /// <summary>One member of an object: its text is the name, and its one child is the value.</summary>
    Member = 3,

    /// <summary>Text in quotes. Its text is what is between those quotes, escapes left as written.</summary>
    Text = 4,

    /// <summary>A number. Its text is exactly what the file wrote; the reader parses no number.</summary>
    Number = 5,

    /// <summary><c>true</c>.</summary>
    True = 6,

    /// <summary><c>false</c>.</summary>
    False = 7,

    /// <summary><c>null</c>.</summary>
    Null = 8,
}
