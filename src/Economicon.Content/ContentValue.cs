// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.Content;

/// <summary>
/// One value of a content file, and where it was written. A handle into the file's table, so holding a whole
/// file's worth of them costs nothing beyond the file itself.
/// </summary>
public readonly record struct ContentValue
{
    private readonly ContentFile? _file;
    private readonly int _index;

    internal ContentValue(ContentFile file, int index)
    {
        _file = file;
        _index = index;
    }

    /// <summary>What this value is.</summary>
    public ContentValueKind Kind => _file is null ? ContentValueKind.None : Node.Kind;

    /// <summary>The ID of the pack this value came from.</summary>
    public string Pack => File.Pack;

    /// <summary>The path of the file this value came from, inside its pack.</summary>
    public string Path => File.Path;

    /// <summary>The 1-based line this value's first character is on.</summary>
    public int Line => Node.Line;

    /// <summary>
    /// The 1-based column of this value's first character, counted in UTF-16 code units as an editor's caret
    /// counts them. For a string and for a member name that first character is the opening quote.
    /// </summary>
    public int Column => Node.Column;

    /// <summary>
    /// Exactly the text the file wrote: a number's digits, a string's or a member name's text between its
    /// quotes with escapes left as written, or the word <c>true</c>, <c>false</c> or <c>null</c>. Empty for
    /// an object and an array. No number is ever parsed here, so a stage that binds one sees every digit.
    /// </summary>
    public string Text => Encoding.UTF8.GetString(RawText);

    /// <summary>
    /// How many values are inside this one: an object's members, an array's items, or 1 for a member, whose
    /// one child is its value. Always 0 for a string, a number and a literal.
    /// </summary>
    public int ChildCount => Node.ChildCount;

    /// <summary>The pack, file, line and column this value was written at, as a fault or a bound field names it.</summary>
    /// <remarks>
    /// The file and the value are reached once each, not once per part: a bound def keeps one of these for
    /// every field it has, so a load of 20,000 defs builds hundreds of thousands of them
    /// (work/m3-defs-binding/progress.md, T10).
    /// </remarks>
    internal ContentLocation Where
    {
        get
        {
            var file = File;
            ref readonly var node = ref file.NodeAt(_index);
            return new ContentLocation(file.Pack, file.Path, node.Line, node.Column);
        }
    }

    /// <summary>
    /// Text exactly as the file wrote it, its quotes included and its escapes unresolved, so it can be
    /// handed straight to a JSON reader or writer rather than transcoded twice. The text of a
    /// <see cref="ContentValueKind.Text"/> or a <see cref="ContentValueKind.Member"/> starts one byte past
    /// its opening quote and ends at its closing one, so the quotes are the bytes on either side of it.
    /// </summary>
    /// <summary>
    /// The text of this value as the file holds it, in the file's own bytes: a field's name, or the digits of
    /// a number. Nothing is copied or decoded, so a stage that reads thousands of names and numbers out of
    /// one file reads the file's memory rather than making a string of each (work/m3-defs-binding/progress.md,
    /// T9).
    /// </summary>
    internal ReadOnlySpan<byte> RawText =>
        Kind == ContentValueKind.Record ? [] : File.Source.Span.Slice(Node.TextStart, Node.TextLength);

    internal ReadOnlyMemory<byte> RecordSource => File.Source.Slice(Node.TextStart, Node.TextLength);

    internal ReadOnlySpan<byte> QuotedText =>
        File.Source.Span.Slice(Node.TextStart - 1, Node.TextLength + 2);

    private ContentFile File =>
        _file ?? throw new InvalidOperationException("This content value is the default value and has no file.");

    private ref readonly ContentNode Node => ref File.NodeAt(_index);

    /// <summary>One of the values inside this one, in the order the file wrote them.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not a child of this value.</exception>
    public ContentValue Child(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, ChildCount);
        return new ContentValue(File, File.ChildAt(Node.ChildStart + index));
    }

    public override string ToString() =>
        FormattableString.Invariant($"{Kind} at {Pack}/{Path}:{Line}:{Column}");
}
