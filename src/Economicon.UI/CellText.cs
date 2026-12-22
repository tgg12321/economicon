// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// The text of a table's visible cells, formatted and laid out in buffers of the table's own. One slot of
/// characters and one of glyphs per visible cell, addressed by the row's place in a ring of slots, so the
/// buffers are the size of the area and never of the source, and a row keeps its slot as the table scrolls.
/// </summary>
internal sealed class CellText
{
    /// <summary>
    /// The characters a cell's slot holds. Every <c>long</c> (20 characters) and every
    /// <see cref="Economicon.Core.Fixed64"/> (<see cref="Economicon.Core.Fixed64.LongestText"/>) fits with
    /// room to spare; longer text is cut to it, because a fixed stride is what makes the slots a ring.
    /// </summary>
    internal const int CharactersPerCell = 32;

    /// <summary>
    /// A cell is one line, so it is laid out at a width no run of its characters can reach; a value wider
    /// than its column keeps its width and whoever draws it clips (<see cref="LaidOutCell.TextWidth"/>).
    /// </summary>
    private const int NeverWraps = int.MaxValue;

    private readonly RowSource _rows;
    private readonly IFontFace _face;
    private readonly int _pixelSize;
    private readonly int _columns;

    private char[] _characters = [];
    private LaidOutGlyph[] _glyphs = [];
    private int[] _lengths = [];
    private int[] _glyphCounts = [];
    private int _rowSlots;

    internal CellText(RowSource rows, IFontFace face, int pixelSize)
    {
        _rows = rows;
        _face = face;
        _pixelSize = pixelSize;
        _columns = rows.ColumnCount;
        Ascent = face.Metrics(pixelSize).Ascent;
    }

    /// <summary>How far the face reaches above the baseline, which is how far text hangs below a row's top.</summary>
    internal int Ascent { get; }

    /// <summary>Makes room for this many rows of slots, the rows a layout of the area can reach.</summary>
    internal void EnsureRoomFor(int rowSlots)
    {
        var cells = rowSlots * _columns;
        if (_lengths.Length < cells)
        {
            _characters = new char[cells * CharactersPerCell];
            _glyphs = new LaidOutGlyph[cells * CharactersPerCell];
            _lengths = new int[cells];
            _glyphCounts = new int[cells];
        }

        _rowSlots = rowSlots;
    }

    /// <summary>
    /// Formats one cell's value into its slot and lays it out, returning how wide the text came out. The
    /// glyphs are placed from the cell's own top left corner, so scrolling the cell does not move them.
    /// </summary>
    internal int Build(int row, int column)
    {
        var slot = SlotOf(row, column);
        var characters = _characters.AsSpan(slot * CharactersPerCell, CharactersPerCell);
        var length = Written(row, column, characters);
        var laidOut = TextLayout.Of(
            characters[..length],
            _face,
            _pixelSize,
            NeverWraps,
            _glyphs.AsSpan(slot * CharactersPerCell, CharactersPerCell));

        _lengths[slot] = length;
        _glyphCounts[slot] = laidOut.GlyphCount;
        return laidOut.Width;
    }

    internal ReadOnlySpan<char> TextOf(int row, int column)
    {
        var slot = SlotOf(row, column);
        return _characters.AsSpan(slot * CharactersPerCell, _lengths[slot]);
    }

    internal ReadOnlySpan<LaidOutGlyph> GlyphsOf(int row, int column)
    {
        var slot = SlotOf(row, column);
        return _glyphs.AsSpan(slot * CharactersPerCell, _glyphCounts[slot]);
    }

    /// <summary>
    /// The value of one cell as invariant text in <paramref name="destination"/>, and how many characters it
    /// took. Text longer than the slot is cut to it; no number is.
    /// </summary>
    private int Written(int row, int column, Span<char> destination)
    {
        int written;
        switch (_rows.KindOf(column))
        {
            case ColumnKind.Whole:
                _ = _rows.Whole(row, column)
                    .TryFormat(destination, out written, default, CultureInfo.InvariantCulture);
                return written;
            case ColumnKind.FixedPoint:
                _ = _rows.FixedPoint(row, column).TryFormat(destination, out written);
                return written;
            default:
                var text = _rows.Text(row, column);
                written = Math.Min(text.Length, destination.Length);
                text[..written].CopyTo(destination);
                return written;
        }
    }

    // A layout lays out at most as many rows as there are slots, so no two visible rows ever share one.
    private int SlotOf(int row, int column) => ((row % _rowSlots) * _columns) + column;
}
