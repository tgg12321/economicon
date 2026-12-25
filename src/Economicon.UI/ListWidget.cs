// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// The state of one widget of the <c>engine:list</c> kind: the rows of a one-column source, which of them the
/// pointer picked, and how far they are scrolled. A list works on only the rows its box reaches, and it does
/// so through a <see cref="TableWidget"/> of its own rather than a realization of its own, so the rows it
/// lays out, the slots their text sits in and the change counts that decide whether to read a row again are
/// the table's one implementation.
/// </summary>
/// <remarks>
/// A list shows one column, so its source has one. A source of several columns is a table, and asking a list
/// to show one of them is a choice about what is shown that nothing in the engine can make.
/// </remarks>
public sealed class ListWidget
{
    /// <summary>What <see cref="SelectedRow"/> holds while the pointer has picked no row.</summary>
    public const int NoRow = TableWidget.NoRow;

    private readonly TableWidget _table;

    /// <summary>The box the last layout gave the list, which is what its rows are drawn across.</summary>
    private LaidOutRect _box;

    /// <summary>A list of these rows, every row this high, in this face.</summary>
    /// <param name="rows">Where the rows read their values; it has one column.</param>
    /// <param name="rowHeight">The height of every row in logical units.</param>
    /// <param name="face">The face every row's text is laid out in.</param>
    /// <param name="pixelSize">The pixel size that text is laid out at.</param>
    /// <exception cref="ArgumentException">The source has other than one column.</exception>
    public ListWidget(RowSource rows, int rowHeight, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.ColumnCount != 1)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "A list shows one column and this source has {0} columns. A source of several columns is "
                        + "a table.",
                    rows.ColumnCount),
                nameof(rows));
        }

        // A list spans its own box, so its rows and their text are placed across the box the tree gave it
        // and the table's one column carries no width of its own.
        _table = new TableWidget(rows, [0], rowHeight, face, pixelSize);
        PixelSize = pixelSize;
    }

    /// <summary>The rows the list shows.</summary>
    public RowSource Rows => _table.Rows;

    /// <summary>The height of every row in logical units.</summary>
    public int RowHeight => _table.RowHeight;

    /// <summary>
    /// How far the rows are scrolled up, in logical units, so a list can stop between two rows. Presentation
    /// state: it is the list's, not the source's. Any value may be set; the next layout clamps it to what the
    /// source and the box allow.
    /// </summary>
    public int ScrollOffset
    {
        get => _table.ScrollOffset;
        set => _table.ScrollOffset = value;
    }

    /// <summary>
    /// How many rows the last layout laid out. Never more than the rows the box shows plus the one part way
    /// out at each end, whatever the source's row count is.
    /// </summary>
    public int RowsLaidOut => _table.RowsLaidOut;

    /// <summary>
    /// How many of the rows the last layout laid out it read and wrote the text of again, because the source
    /// reported the row changed and the value really did move, or because the row had just come into view.
    /// </summary>
    public int RowTextsRebuilt => _table.CellTextsRebuilt;

    /// <summary>
    /// The row of the source the pointer picked, or <see cref="NoRow"/> when it has picked none. A row the
    /// source no longer has is dropped by the next layout rather than drawn on another row's values.
    /// </summary>
    public int SelectedRow => _table.SelectedRow;

    /// <summary>
    /// The rows the last layout reached, one cell each because a list is one column: the source row each
    /// reads, where its text sits and how wide that text came out. The span is the list's own buffer: the
    /// next layout writes over it.
    /// </summary>
    public ReadOnlySpan<LaidOutCell> RowsShown => _table.Cells;

    /// <summary>Where the list drew one of <see cref="RowsShown"/>, across the whole box the tree gave it.</summary>
    public LaidOutRect RectangleOf(LaidOutCell row) =>
        new(_box.X, row.Rectangle.Y, _box.Width, RowHeight);

    /// <summary>
    /// The text of a row the last layout laid out, in invariant culture. The span is the list's own buffer:
    /// the next layout writes over it.
    /// </summary>
    /// <param name="row">A row of <see cref="RowsShown"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The last layout did not lay that row out.</exception>
    public ReadOnlySpan<char> TextOf(LaidOutCell row) => _table.TextOf(row);

    /// <summary>The glyphs of a row's text, placed from the top left corner of <see cref="RectangleOf"/>.</summary>
    public ReadOnlySpan<LaidOutGlyph> GlyphsOf(LaidOutCell row) => _table.GlyphsOf(row);

    /// <summary>
    /// Picks a row of the source, or <see cref="NoRow"/> for none. Presentation state: what is picked is
    /// never saved, hashed or sent to the simulation.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The source has no such row.</exception>
    public void Select(int row) => _table.Select(row);

    /// <summary>The pixel size the rows' glyphs were laid out at, which whoever draws them looks them up by.</summary>
    internal int PixelSize { get; }

    /// <summary>
    /// Answers one navigation action while the list holds the focus, and whether the list took it. The rows
    /// are the table's, so the arrows, Home, End and the page keys are the table's answer over one column
    /// and no headers: the sideways arrows and activating are left to whoever asked.
    /// </summary>
    internal bool Navigate(NavigationAction action) => _table.Navigate(action);

    /// <summary>
    /// Whether anything the list shows has moved since it was last laid out, which is the table's own answer
    /// over its rows, their order and where they are scrolled to.
    /// </summary>
    internal bool MustLayOutAgain() => _table.MustLayOutAgain();

    internal void StartLayout() => _table.StartLayout();

    internal void WriteShownText(ShownText into) => _table.WriteShownText(into, theStyleSizesIt: false);

    internal void MakeEverythingStale() => _table.MakeEverythingStale();

    /// <summary>
    /// Takes the wheel if the rows can still move the way it turned, and leaves it to whatever holds the list
    /// if they cannot, so a list scrolled to its bottom carries on scrolling the page it sits in. The range
    /// is the one the last layout found; the next layout clamps the offset to it in any case.
    /// </summary>
    internal bool TakeTheWheel(int notches, int stepInLogicalUnits) =>
        _table.TakeTheWheel(notches, stepInLogicalUnits);

    /// <summary>The rows a reader of the screen sees, which are the table's over the list's one column.</summary>
    internal WidgetRows TheRowsItShows() => _table.TheRowsItShows();

    /// <summary>
    /// Picks the row drawn at a point in the pixels of the last layout, or <see cref="NoRow"/> when the point
    /// is past the last row. The rows are compared in pixels, so a click lands on the row whose pixels the
    /// pointer is really over.
    /// </summary>
    internal void SelectTheRowAt(WidgetTree tree, int xInPixels, int yInPixels)
    {
        foreach (var row in RowsShown)
        {
            if (tree.PixelsOf(RectangleOf(row)).Contains(xInPixels, yInPixels))
            {
                _table.Select(row.Row);
                return;
            }
        }

        _table.Select(NoRow);
    }

    /// <summary>
    /// Lays the visible rows out in the box the tree gave the list, clipped to what it shows, in the face its
    /// screen is drawn in or in its own where there is none.
    /// </summary>
    internal void LayOut(LaidOutRect box, LaidOutRect clip, IFontFace? face)
    {
        _box = box;
        _table.DrawAt(rowHeight: null, pixelSize: null, face);
        _table.LayOut(box, clip);
    }
}
