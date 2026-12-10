// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// Where each character of a rule sits in the line of the content file that wrote it. A rule written with no
/// JSON escape is one column a character, which is the default value here; <c>s</c> is six columns and
/// one character, so everything after one has to count the columns the escape took.
/// </summary>
internal readonly struct RuleColumns
{
    // How far past the rule's first character each character is, the end of the rule last. Null for a rule
    // with no escape in it, which is every rule a pack writes in practice: one column a character.
    private readonly int[]? _offsets;

    private RuleColumns(int[] offsets) => _offsets = offsets;

    /// <summary>
    /// The columns of a rule the file wrote as <paramref name="asWritten"/>, between its quotes and with its
    /// escapes unresolved, whose escapes resolve to <paramref name="characters"/> characters.
    /// </summary>
    public static RuleColumns Of(string asWritten, int characters)
    {
        if (!asWritten.Contains('\\', StringComparison.Ordinal))
        {
            return default;
        }

        var offsets = new int[characters + 1];
        var column = 0;
        var index = 0;
        while (index < characters && column < asWritten.Length)
        {
            offsets[index++] = column;
            column += ColumnsOfOne(asWritten, column);
        }

        // The end of the rule, and whatever the escapes did not account for: a fault at the end of the text
        // is reported one past its last character.
        for (; index <= characters; index++)
        {
            offsets[index] = column;
        }

        return new RuleColumns(offsets);
    }

    /// <summary>How many columns past the rule's first character the character at <paramref name="index"/> is.</summary>
    public int OffsetOf(int index) => _offsets is null ? index : _offsets[index];

    // The content reader has already refused an escape that is not one of JSON's, so a backslash here is
    // always followed by the letter of an escape or by the four hex digits of a \u.
    private static int ColumnsOfOne(string asWritten, int column)
    {
        if (asWritten[column] != '\\' || column + 1 >= asWritten.Length)
        {
            return 1;
        }

        return asWritten[column + 1] == 'u' ? 6 : 2;
    }
}
