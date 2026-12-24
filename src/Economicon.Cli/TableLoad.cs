// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Render;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The load the <c>table-load</c> scenario measures: one table of 10,000 rows by 8 columns of text, whole
/// numbers and fixed-point values, laid out and written to a draw list every frame while a thousand rows'
/// values move, the view scrolls a row and the table is re-sorted by a changing column once a second
/// (goal.md, <c>Performance</c>). No GPU and no window: what a frame costs here is the table's own work.
/// </summary>
/// <remarks>
/// A frame times itself as well as being timed by the bench, because the frames that sort have to be told
/// apart from the rest: the harness reports one median over a pass and a sort every 144th frame would hide
/// in it. The two readings come from the same clock and the same rule as the harness's
/// (<see cref="ScenarioMeasurement.Nanoseconds"/>), so the numbers beside each other can be compared.
/// </remarks>
internal sealed class TableLoad
{
    /// <summary>The columns every row holds, whatever size the run is.</summary>
    internal const int Columns = 8;

    /// <summary>A row's height in logical units, which with the area's height is what fits on a screen.</summary>
    internal const int RowHeight = 24;

    /// <summary>How often the table is re-sorted: once a second at 144 frames a second.</summary>
    internal const int SortEveryFrames = 144;

    // The text's size in pixels. Small enough that eight columns of a 2,560-unit area hold the longest value
    // a cell can show, so no frame is cheap for having cut text off at a column's edge.
    private const int PixelSize = 8;

    // A table lays out the rows the area shows and up to two beyond it, so the buffers a caller hands in are
    // sized for that many rows of quads, runs and glyphs and never grown again.
    private const int RowsBeyondTheArea = 2;

    // The share of the source's rows whose values move every frame: a tenth, which at the shape goal.md names
    // is the thousand rows of ten thousand it asks for.
    private const int ChangedRowsShare = 10;

    // The colours the table draws in, which a game or a mod reads from its own content: three greys, because
    // nothing about a colour changes what a frame costs.
    internal static readonly TableTints Tints = new(
        new Rgba(16, 16, 16, 255),
        new Rgba(32, 32, 32, 255),
        new Rgba(224, 224, 224, 255),
        new Rgba(48, 48, 48, 255),
        new Rgba(64, 64, 64, 255),
        new Rgba(80, 96, 128, 255));

    private readonly TimeProvider _time;
    private readonly TableLoadSize _size;
    private readonly TableLoadRows _rows;
    private readonly TableWidget _table;
    private readonly WidgetTree _tree;
    private readonly UiDrawList _list;

    // What each measured frame cost, in the clock's own timestamps: the pass's own window into which frames
    // sorted and which did not. Filled by the frames and read after the pass.
    private readonly long[] _frameCosts;
    private readonly int _warmUpFrames;
    private readonly int _sortEveryFrames;

    // The number of the frame last run, or -1 before the first one: what the report names, since the table
    // and the draw list beside it still hold that frame's work.
    private long _lastFrame = -1;

    private long _framesRun;
    private long _sortsRun;
    private long _cellTextsRebuilt;
    private long _rowsLaidOut;
    private long _widgetsLaidOutAgain;

    internal TableLoad(
        TimeProvider time,
        TableLoadSize size,
        IFontFace face,
        int warmUpFrames,
        int measuredFrames,
        int sortEveryFrames)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfLessThan(size.AreaWidth, Columns, nameof(size));
        ArgumentOutOfRangeException.ThrowIfLessThan(size.AreaHeight, RowHeight, nameof(size));
        ArgumentOutOfRangeException.ThrowIfNegative(warmUpFrames);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(measuredFrames);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sortEveryFrames);

        // A run whose source cannot fill its area would scroll nowhere and lay out fewer rows than the load
        // is about, so the size is refused rather than quietly measuring a smaller table.
        ArgumentOutOfRangeException.ThrowIfLessThan(size.Rows, size.VisibleRows, nameof(size));

        _time = time;
        _size = size;
        _warmUpFrames = warmUpFrames;
        _sortEveryFrames = sortEveryFrames;
        _frameCosts = new long[measuredFrames];
        _rows = new TableLoadRows(size.Rows, Columns);

        Span<int> columnWidths = stackalloc int[Columns];
        columnWidths.Fill(size.AreaWidth / Columns);
        _table = new TableWidget(_rows, columnWidths, RowHeight, face, PixelSize);
        _tree = new WidgetTree();
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Grow = 1 },
            _table,
            "table");

        // The buffers are the caller's, sized once for the most a frame can write: one row background and one
        // box a cell, a glyph run a cell, and the most glyphs a cell's text can hold.
        var rowSlots = size.VisibleRows + RowsBeyondTheArea;
        _list = new UiDrawList(
            new DrawQuad[rowSlots * (1 + Columns)],
            new DrawGlyphRun[rowSlots * Columns],
            new LaidOutGlyph[rowSlots * Columns * TableWidget.CharactersPerCell]);
    }

    /// <summary>The rows the area shows whole, which is what a frame may lay out, give or take its edges.</summary>
    internal int VisibleRows => _size.VisibleRows;

    /// <summary>How many rows' values the source moves and reports changed every frame.</summary>
    internal int ChangedRowsPerFrame => Math.Max(1, _size.Rows / ChangedRowsShare);

    /// <summary>What the frames wrote, for a scene that draws the load rather than only costing it.</summary>
    internal UiDrawList DrawList => _list;

    /// <summary>The area the tree is laid out in, in logical units.</summary>
    internal (int Width, int Height) Area => (_size.AreaWidth, _size.AreaHeight);

    /// <summary>The rows the last frame laid out and drew.</summary>
    internal int RowsLaidOut => _table.RowsLaidOut;

    /// <summary>The cells whose text the last frame laid out again, which is its glyph runs rebuilt.</summary>
    internal int CellTextsRebuilt => _table.CellTextsRebuilt;

    /// <summary>The widgets the last frame laid out again.</summary>
    internal int WidgetsLaidOutAgain => _tree.WidgetsLaidOutAgain;

    /// <summary>The sorts the frames so far ran.</summary>
    internal long SortsRun => _sortsRun;

    /// <summary>Where the view is, in logical units down the table.</summary>
    internal int ScrollOffset => _table.ScrollOffset;

    /// <summary>The number of the frame last run, or -1 before the first one.</summary>
    internal long LastFrame => _lastFrame;

    /// <summary>What a pass did, in one line, for whoever reads a report of it.</summary>
    internal string Produced => FormattableString.Invariant(
        $"{_framesRun} frames of {_size.Rows} rows by {Columns} columns, {_rowsLaidOut} rows laid out a frame, {_widgetsLaidOutAgain} widgets laid out a frame, {_sortsRun} sorts, {_cellTextsRebuilt} cell texts read again");

    /// <summary>
    /// What the last frame laid out and drew, as one JSON object, or the JSON <c>null</c> before the first
    /// frame: the frame's number, whether it sorted and by what, where the view was, the rows it laid out, the
    /// cell texts it read again, the widgets it laid out again and the quads, runs and glyphs it wrote (goal.md, <c>Visibility</c>). Built
    /// here and nowhere else, so a measured frame never pays for it; the table and the draw list still hold
    /// that frame's work when it is read.
    /// </summary>
    internal string LastFrameJson
    {
        get
        {
            if (_lastFrame < 0)
            {
                return "null";
            }

            using var json = new MemoryStream();
            using (var writer = new Utf8JsonWriter(json))
            {
                writer.WriteStartObject();
                writer.WriteNumber("frame", _lastFrame);
                writer.WriteBoolean("sorted", SortsOn(_lastFrame));
                writer.WriteNumber("sortedColumn", _table.SortedColumn);
                writer.WriteString("sortedDirection", _table.SortedDirection.ToString());
                writer.WriteNumber("scrollOffset", _table.ScrollOffset);
                writer.WriteNumber("rowsLaidOut", _table.RowsLaidOut);
                writer.WriteNumber("cellTextsRebuilt", _table.CellTextsRebuilt);
                writer.WriteNumber("widgetsLaidOutAgain", _tree.WidgetsLaidOutAgain);
                writer.WriteNumber("quads", _list.Quads.Length);
                writer.WriteNumber("glyphRuns", _list.GlyphRuns.Length);
                writer.WriteNumber("glyphs", _list.Glyphs.Length);
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }

    /// <summary>
    /// The whole numbers a pass leaves behind: the frames and sorts it ran, the rows the area shows, the most
    /// rows any frame laid out, the cell texts its frames read again, the most widgets any frame after the
    /// first laid out again, and what a frame that sorts cost beside one that did not (goal.md, <c>Visibility</c>). Read after a pass, never by a frame.
    /// </summary>
    internal IReadOnlyDictionary<string, long> Counts()
    {
        var sortingFrames = new List<long>();
        var otherFrames = new List<long>();
        for (var measured = 0; measured < _frameCosts.Length; measured++)
        {
            var frame = _warmUpFrames + measured;
            (SortsOn(frame) ? sortingFrames : otherFrames).Add(_frameCosts[measured]);
        }

        var sorting = TimesOf(sortingFrames);
        var others = TimesOf(otherFrames);
        return new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["framesRun"] = _framesRun,
            ["sortsRun"] = _sortsRun,
            ["visibleRows"] = VisibleRows,
            ["rowsLaidOut"] = _rowsLaidOut,
            ["cellTextsRebuilt"] = _cellTextsRebuilt,
            ["widgetsLaidOutAgain"] = _widgetsLaidOutAgain,
            ["sortingFrameMedianNanoseconds"] = sorting.Median,
            ["sortingFrameMaximumNanoseconds"] = sorting.Maximum,
            ["otherFrameMedianNanoseconds"] = others.Median,
            ["otherFrameMaximumNanoseconds"] = others.Maximum,
        };
    }

    /// <summary>
    /// Forgets the frames run so far, so the next one is the pass's first: a caller that had to run frames
    /// before the pass (a drawn scene fills its glyph atlas over real frames) reports the pass's counts and
    /// not theirs. The layout, the sorted order and the cell text stay as they are, which is the point of
    /// having run them.
    /// </summary>
    internal void Restart()
    {
        Array.Clear(_frameCosts);
        _lastFrame = -1;
        _framesRun = 0;
        _sortsRun = 0;
        _cellTextsRebuilt = 0;
        _rowsLaidOut = 0;
        _widgetsLaidOutAgain = 0;
    }

    /// <summary>
    /// The frame the bench times: the table is re-sorted where the frame falls on a sort, laid out, and
    /// written to a draw list. Nothing else, so what is measured is layout, sorting, cell text and the draw
    /// list and not the source feeding it (goal.md, <c>Performance</c>). Frames are numbered from the first
    /// warm-up frame, as the bench numbers its ticks.
    /// </summary>
    internal void RunFrame(long frame)
    {
        var start = _time.GetTimestamp();
        if (SortsOn(frame))
        {
            // A different column every sort, and the other direction with it, so the three column kinds and
            // both directions are all sorted by over a pass and no sort reuses the order the last one left.
            var sort = frame / _sortEveryFrames;
            _table.SortBy(
                (int)(sort % Columns),
                (sort % 2) == 0 ? SortDirection.Ascending : SortDirection.Descending);
            _sortsRun++;
        }

        _tree.LayOut(_size.AreaWidth, _size.AreaHeight);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, WidgetLooks.Neutral with { Table = Tints });
        var cost = _time.GetTimestamp() - start;

        var measured = frame - _warmUpFrames;
        if (measured >= 0 && measured < _frameCosts.Length)
        {
            _frameCosts[measured] = cost;
        }

        _lastFrame = frame;
        _framesRun++;
        _cellTextsRebuilt += _table.CellTextsRebuilt;
        if (_table.RowsLaidOut > _rowsLaidOut)
        {
            _rowsLaidOut = _table.RowsLaidOut;
        }

        // Past the first frame, which lays the screen out from nothing: what a frame of the load really costs
        // is what it has to lay out again, and a cache that worked leaves only the table.
        if (frame > 0 && _tree.WidgetsLaidOutAgain > _widgetsLaidOutAgain)
        {
            _widgetsLaidOutAgain = _tree.WidgetsLaidOutAgain;
        }
    }

    /// <summary>
    /// What happens to the table between frames and is not measured as part of one: a thousand rows' values
    /// move and are reported, and the view scrolls a row, wrapping to the top when it reaches the last row
    /// the area can show.
    /// </summary>
    internal void BeforeFrame(long frame)
    {
        _rows.Change((int)(frame % (_size.Rows - ChangedRowsPerFrame)), ChangedRowsPerFrame);

        // A table clamps its offset to its source, so the scroll wraps to the top at the last row the area
        // can show: without that a long pass would stop scrolling part way and measure a view that never moves.
        _table.ScrollOffset = (int)(frame % (_size.Rows - VisibleRows + 1)) * RowHeight;
    }

    private bool SortsOn(long frame) => (frame % _sortEveryFrames) == 0;

    // The middle and the largest of a set of frame costs, in nanoseconds by the harness's own rule. The list
    // is sorted in place, which is why nothing reads it again afterwards.
    private (long Median, long Maximum) TimesOf(List<long> costs)
    {
        if (costs.Count == 0)
        {
            return (0, 0);
        }

        costs.Sort();
        return (Nanoseconds(costs[costs.Count / 2]), Nanoseconds(costs[^1]));
    }

    private long Nanoseconds(long timestamps) =>
        ScenarioMeasurement.Nanoseconds(timestamps, _time.TimestampFrequency);
}
