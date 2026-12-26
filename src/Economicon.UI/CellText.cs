// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The text of a table's visible cells, formatted and laid out in buffers of the table's own. One slot of
/// characters and one of glyphs per visible cell, addressed by the cell's place in the order the table shows
/// rather than by its row, so the buffers are the size of the area and never of the source, and a row keeps
/// its slot as the table scrolls. Positions are keyed on because they are one run and rows under a sort are
/// not: two visible rows could land on one slot, while two visible positions never can.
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

    /// <summary>What a slot of rows holds before any row has been read into it.</summary>
    private const int NoRow = -1;

    /// <summary>The width of a slot whose text has to be laid out again, whatever characters it holds.</summary>
    private const int NotLaidOut = -1;

    private readonly RowSource _rows;

    /// <summary>How many decimal places each column shows, <see cref="Fixed64.EveryPlace"/> for all of them.</summary>
    private readonly int[] _decimalPlaces;

    private readonly IFontFace _ownFace;
    private readonly int _ownPixelSize;
    private IFontFace _face;
    private int _pixelSize;
    private readonly int _columns;

    /// <summary>Where a cell's value is formatted before it is compared with the text the slot already holds.</summary>
    private readonly char[] _scratch = new char[CharactersPerCell];

    private char[] _characters = [];
    private LaidOutGlyph[] _glyphs = [];
    private int[] _lengths = [];
    private int[] _glyphCounts = [];
    private int[] _widths = [];

    /// <summary>The layout that last wrote each cell's slot, against <see cref="_layoutStamp"/>.</summary>
    private int[] _builtBy = [];

    /// <summary>The row the slot of each position holds the text of, or <c>-1</c> for a slot no row has used.</summary>
    private int[] _slotRows = [];

    /// <summary>The source's change count for that row when the slot's text was read, so a report shows up.</summary>
    private int[] _slotChangeCounts = [];

    private int _rowSlots;
    private int _layoutStamp;

    internal CellText(RowSource rows, IFontFace face, int pixelSize, ReadOnlySpan<int> decimalPlaces)
    {
        _rows = rows;
        _decimalPlaces = PlacesOfEveryColumn(rows.ColumnCount, decimalPlaces);
        _ownFace = face;
        _face = face;
        _ownPixelSize = pixelSize;
        _pixelSize = pixelSize;
        _columns = rows.ColumnCount;
        Ascent = face.Metrics(pixelSize).Ascent;
    }

    /// <summary>How far the face reaches above the baseline, which is how far text hangs below a row's top.</summary>
    internal int Ascent { get; private set; }

    /// <summary>The pixel size the glyphs were laid out at, which whoever draws them looks them up by.</summary>
    internal int PixelSize => _pixelSize;

    /// <summary>The size they are laid out at where no style sets one.</summary>
    internal int OwnPixelSize => _ownPixelSize;

    /// <summary>
    /// Lays the cells out at that size and in that face, or at the table's own where there is none, and
    /// answers whether either moved, which is when every cell has to be read again.
    /// </summary>
    internal bool DrawAt(int? pixelSize, IFontFace? face)
    {
        var size = pixelSize ?? _ownPixelSize;
        var drawnIn = face ?? _ownFace;
        if (size == _pixelSize && ReferenceEquals(drawnIn, _face))
        {
            return false;
        }

        _pixelSize = size;
        _face = drawnIn;
        Ascent = _face.Metrics(size).Ascent;
        return true;
    }

    /// <summary>How many cells' text the layout that is running read and wrote again.</summary>
    internal int Rebuilt { get; private set; }

    /// <summary>Makes room for this many rows of slots, the rows a layout of the area can reach.</summary>
    internal void EnsureRoomFor(int rowSlots)
    {
        // Sized apart from the cell buffers, which a source of no columns leaves empty at every area size.
        if (_slotRows.Length < rowSlots)
        {
            _slotRows = new int[rowSlots];
            _slotChangeCounts = new int[rowSlots];
        }

        var cells = rowSlots * _columns;
        if (_lengths.Length < cells)
        {
            _characters = new char[cells * CharactersPerCell];
            _glyphs = new LaidOutGlyph[cells * CharactersPerCell];
            _lengths = new int[cells];
            _glyphCounts = new int[cells];
            _widths = new int[cells];
            _builtBy = new int[cells];
        }

        if (_rowSlots != rowSlots)
        {
            // Slots just made read as holding row 0, and a different count of them sends positions to other
            // slots, so no slot can be trusted to hold the text of the row that now lands on it.
            _rowSlots = rowSlots;
            _slotRows.AsSpan(0, rowSlots).Fill(NoRow);
        }
    }

    /// <summary>
    /// Forgets what every slot holds, so the next layout reads and lays out the text of every cell it draws.
    /// A change of display scale needs this: the characters are the same, but the glyphs are laid out at
    /// another pixel size, and no count the source keeps per row can see that.
    /// </summary>
    internal void MakeEverythingStale()
    {
        _slotRows.AsSpan().Fill(NoRow);

        // No text is of a width below zero, so this marks a slot whose glyphs have to be laid out again. The
        // characters stay readable meanwhile: a switch of the look reads what the cells of a table still show,
        // and a table in a tab the player left may wait long for its next layout.
        _widths.AsSpan().Fill(NotLaidOut);
    }

    /// <summary>Starts a layout: what it rebuilt is counted and stamped from here.</summary>
    internal void StartLayout()
    {
        _layoutStamp++;
        Rebuilt = 0;
    }

    /// <summary>
    /// Says whether the cells of the row shown at a position have to be read again: either the position's
    /// slot held another row, or the source reported this one changed since its text was read. A caller that
    /// is told to read calls <see cref="Reread"/> for every one of the row's columns, which makes it current.
    /// </summary>
    internal bool MustReread(int position, int row)
    {
        var rowSlot = position % _rowSlots;
        var changeCount = _rows.ChangeCountOf(row);

        // Counts are compared for inequality, not order, so a count that wrapped still reads as changed.
        if (_slotRows[rowSlot] == row && _slotChangeCounts[rowSlot] == changeCount)
        {
            return false;
        }

        _slotRows[rowSlot] = row;
        _slotChangeCounts[rowSlot] = changeCount;
        return true;
    }

    /// <summary>
    /// Reads one cell's value and, when it formats to something other than what its slot holds, writes it
    /// there and lays it out again. Returns how wide the cell's text is either way. The glyphs are placed
    /// from the cell's own top left corner, so scrolling the cell does not move them.
    /// </summary>
    internal int Reread(int position, int row, int column)
    {
        var slot = SlotOf(position, column);
        var length = Written(_rows, row, column, _scratch, _decimalPlaces[column]);
        var characters = _characters.AsSpan(slot * CharactersPerCell, CharactersPerCell);
        if (_widths[slot] != NotLaidOut
            && length == _lengths[slot]
            && _scratch.AsSpan(0, length).SequenceEqual(characters[..length]))
        {
            return _widths[slot];
        }

        _scratch.AsSpan(0, length).CopyTo(characters);
        var laidOut = TextLayout.Of(
            characters[..length],
            _face,
            _pixelSize,
            NeverWraps,
            _glyphs.AsSpan(slot * CharactersPerCell, CharactersPerCell));

        _lengths[slot] = length;
        _glyphCounts[slot] = laidOut.GlyphCount;
        _widths[slot] = laidOut.Width;
        _builtBy[slot] = _layoutStamp;
        Rebuilt++;
        return laidOut.Width;
    }

    /// <summary>How wide the text a cell's slot already holds came out, without reading the value again.</summary>
    internal int WidthOf(int position, int column) => _widths[SlotOf(position, column)];

    /// <summary>Whether the layout that is running wrote this cell's text, rather than keeping what it had.</summary>
    internal bool WasRebuilt(int position, int column) => _builtBy[SlotOf(position, column)] == _layoutStamp;

    internal ReadOnlySpan<char> TextOf(int position, int column)
    {
        var slot = SlotOf(position, column);
        return _characters.AsSpan(slot * CharactersPerCell, _lengths[slot]);
    }

    internal ReadOnlySpan<LaidOutGlyph> GlyphsOf(int position, int column)
    {
        var slot = SlotOf(position, column);
        return _glyphs.AsSpan(slot * CharactersPerCell, _glyphCounts[slot]);
    }

    /// <summary>
    /// The value of one cell of <paramref name="rows"/> as invariant text in <paramref name="destination"/>,
    /// and how many characters it took. Text longer than the destination is cut to it; no number is. A reader
    /// of the screen formats a row past the visible ones through this, so a cell it reports reads exactly as
    /// the same cell drawn on screen does.
    /// </summary>
    internal static int Written(
        RowSource rows, int row, int column, Span<char> destination, int decimalPlaces)
    {
        int written;
        switch (rows.KindOf(column))
        {
            case ColumnKind.Whole:
                _ = rows.Whole(row, column)
                    .TryFormat(destination, out written, default, CultureInfo.InvariantCulture);
                return written;
            case ColumnKind.FixedPoint:
                _ = rows.FixedPoint(row, column).TryFormat(destination, out written, decimalPlaces);
                return written;
            default:
                var text = rows.Text(row, column);
                written = Math.Min(text.Length, destination.Length);
                text[..written].CopyTo(destination);
                return written;
        }
    }

    // A column the caller wrote no places for shows every place, so the places are held for every column
    // and a cell reads one array entry rather than asking whether there are any.
    private static int[] PlacesOfEveryColumn(int columns, ReadOnlySpan<int> decimalPlaces)
    {
        var places = new int[columns];
        places.AsSpan().Fill(Fixed64.EveryPlace);
        decimalPlaces[..Math.Min(decimalPlaces.Length, columns)].CopyTo(places);
        return places;
    }

    // A layout lays out at most as many positions as there are slots, so no two visible ones ever share one.
    private int SlotOf(int position, int column) => ((position % _rowSlots) * _columns) + column;
}
