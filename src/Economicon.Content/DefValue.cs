// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One value in a def's tree, with the pack, file and line it was written at. A def is one of these, and so
/// is every field, list item and nested record inside it. Numbers keep the digits they were written with, so
/// the field's own type decides what they mean and nothing is rounded on the way in.
/// </summary>
internal sealed class DefValue
{
    private DefValue(DefValueKind kind, ContentPosition position, string text, DefField[] fields, DefValue[] items)
    {
        Kind = kind;
        Position = position;
        Text = text;
        Fields = fields;
        Items = items;
    }

    /// <summary>What kind of value this is.</summary>
    public DefValueKind Kind { get; }

    /// <summary>Where it was written.</summary>
    public ContentPosition Position { get; }

    /// <summary>
    /// The text of a <see cref="DefValueKind.Text"/> or the digits of a <see cref="DefValueKind.Number"/>;
    /// empty otherwise.
    /// </summary>
    public string Text { get; }

    /// <summary>The fields of a record, in the order they were written; empty otherwise.</summary>
    public IReadOnlyList<DefField> Fields { get; }

    /// <summary>The items of a list, in the order they were written; empty otherwise.</summary>
    public IReadOnlyList<DefValue> Items { get; }

    /// <summary>A record with the fields given, in that order.</summary>
    public static DefValue Record(ContentPosition position, params DefField[] fields)
        => new(DefValueKind.Record, position, string.Empty, fields, []);

    /// <summary>A list with the items given, in that order.</summary>
    public static DefValue List(ContentPosition position, params DefValue[] items)
        => new(DefValueKind.List, position, string.Empty, [], items);

    /// <summary>A value with no fields or items: text, a number, a truth value or nothing at all.</summary>
    public static DefValue Scalar(DefValueKind kind, ContentPosition position, string text)
        => new(kind, position, text, [], []);
}
