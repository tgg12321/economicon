// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A table drawn from the theme its screen carries (goal work/m5-themes-text, T7): the rows, cells and text
/// from the style of the table kind, and the header strip from the <c>header</c> class over it, which is how
/// a theme styles the parts of one widget apart from each other. The row height and the size of the text come
/// from the same style, so a theme that changes a size lays the table out again.
/// </summary>
[TestFixture]
internal sealed class TableStylingTests
{
    private const int OwnRowHeight = 20;
    private const int OwnPixelSize = 6;
    private const int StyledRowHeight = 25;
    private const int StyledPixelSize = 4;
    private const int ScreenWidth = 180;
    private const int ScreenHeight = 200;

    /// <summary>The quads of the header strip come first, one per column, then the rows.</summary>
    private const int FirstRowQuad = 2;

    /// <summary>The glyph runs of the headers come first too, so a cell's text starts after them.</summary>
    private const int FirstCellRun = 2;

    private static readonly int[] ColumnWidths = [80, 40];
    private static readonly string[] Headers = ["good", "stock"];
    private static readonly string[] Names = ["Grain", "Iron", "Cloth"];
    private static readonly long[] Stock = [120L, 4L, 0L];

    private static readonly string Styled = Themes.Style(
        WidgetTree.Table,
        $$"""
        "background": "#010101",
        "surface": "#020202",
        "foreground": "#030303",
        "accent": "#040404",
        "selectedForeground": "#070707",
        "height": { "pixels": {{StyledRowHeight}} },
        "fontSize": { "pixels": {{StyledPixelSize}} }
        """);

    /// <summary>The same table style with the ink of the picked row left out of it.</summary>
    private static readonly string StyledWithNoInkForThePickedRow = Themes.Style(
        WidgetTree.Table,
        """
        "foreground": "#030303",
        "accent": "#040404"
        """);

    private static readonly string StyledHeader = Themes.Style(
        WidgetTree.Table,
        """
        "surface": "#050505",
        "accent": "#060606"
        """,
        TableWidget.HeaderStyleClass);

    private static readonly Rgba RowBackground = new(1, 1, 1, 255);
    private static readonly Rgba CellBox = new(2, 2, 2, 255);
    private static readonly Rgba Ink = new(3, 3, 3, 255);
    private static readonly Rgba SelectedRow = new(4, 4, 4, 255);
    private static readonly Rgba SelectedRowInk = new(7, 7, 7, 255);
    private static readonly Rgba Header = new(5, 5, 5, 255);
    private static readonly Rgba SortedHeader = new(6, 6, 6, 255);

    private TableWidget _table = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private int _widget;

    [SetUp]
    public void SetUp()
    {
        _table = new TableWidget(
            new WrittenRows([Names, Stock]),
            ColumnWidths,
            OwnRowHeight,
            new FixedAdvanceFontFace(),
            OwnPixelSize,
            Headers);
        _tree = new WidgetTree();
        _tree.Restyle(Themes.Resolved(Styled, StyledHeader));
        _widget = Trees.WithTable(_tree, _table);
        _list = new UiDrawList(new DrawQuad[64], new DrawGlyphRun[64], new LaidOutGlyph[1024]);
    }

    [Test]
    public void WriteDrawList_ATableAThemeStyles_PaintsItsRowsAndCellsInThatStylesColours()
    {
        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[FirstRowQuad].Tint, Is.EqualTo(RowBackground), "the row behind the cells");
            Assert.That(_list.Quads[FirstRowQuad + 1].Tint, Is.EqualTo(CellBox), "the first cell");
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(Ink));
        });
    }

    [Test]
    public void WriteDrawList_ATableAThemeStyles_PaintsItsHeaderStripFromTheHeaderClass()
    {
        _table.SortBy(1, SortDirection.Ascending);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(Header), "the column that is not sorted by");
            Assert.That(_list.Quads[1].Tint, Is.EqualTo(SortedHeader), "the sorted column");
        });
    }

    [Test]
    public void WriteDrawList_ThePickedRowOfAStyledTable_PaintsThatRowInTheStylesAccent()
    {
        _table.Select(0);

        Draw();

        Assert.That(_list.Quads[FirstRowQuad].Tint, Is.EqualTo(SelectedRow));
    }

    /// <summary>
    /// The text of the picked row is drawn in the ink the style keeps for it and the other rows in the
    /// plain one. Without an ink of its own the row's text stays the colour it had on the row's own fill,
    /// which is what nearly took the idle game's picked row off the screen
    /// (work/idle-game-polish/goal.md, <i>Readable at a glance</i>).
    /// </summary>
    [Test]
    public void WriteDrawList_ThePickedRowOfAStyledTable_DrawsItsTextInTheInkThatStyleKeepsForIt()
    {
        _table.Select(0);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.GlyphRuns[FirstCellRun].Tint, Is.EqualTo(SelectedRowInk), "the picked row");
            Assert.That(
                _list.GlyphRuns[FirstCellRun + 2].Tint, Is.EqualTo(Ink), "the row below it");
        });
    }

    /// <summary>
    /// A theme that keeps no ink for the picked row leaves its text the colour of every other row's, which
    /// is what every theme written before this field said.
    /// </summary>
    [Test]
    public void WriteDrawList_ThePickedRowOfATableWhoseStyleKeepsNoInkForIt_DrawsItsTextInThePlainInk()
    {
        _tree.Restyle(Themes.Resolved(StyledWithNoInkForThePickedRow, StyledHeader));
        _table.Select(0);

        Draw();

        Assert.That(_list.GlyphRuns[FirstCellRun].Tint, Is.EqualTo(Ink));
    }

    [Test]
    public void LayOut_ATableWhoseStyleSetsAHeightAndAFontSize_LaysItsRowsOutAtThoseSizes()
    {
        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_table.RowHeight, Is.EqualTo(StyledRowHeight));
            Assert.That(_list.Quads[FirstRowQuad].Rectangle.Height, Is.EqualTo(StyledRowHeight));
            Assert.That(_list.GlyphRuns[0].PixelSize, Is.EqualTo(StyledPixelSize));
        });
    }

    [Test]
    public void LayOut_AfterATablesStyleStoppedSettingASize_GoesBackToItsOwnSizes()
    {
        Draw();

        _tree.Restyle(ResolvedTheme.Nothing);
        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_table.RowHeight, Is.EqualTo(OwnRowHeight));
            Assert.That(_list.GlyphRuns[0].PixelSize, Is.EqualTo(OwnPixelSize));
            Assert.That(_list.Quads[FirstRowQuad].Tint, Is.EqualTo(NeutralLook.RowBackground));
        });
    }

    [Test]
    public void WriteDrawList_ATableNoThemeStyles_PaintsItInTheEnginesNeutralColours()
    {
        _tree.Restyle(ResolvedTheme.Nothing);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(NeutralLook.Header));
            Assert.That(_list.Quads[FirstRowQuad + 1].Tint, Is.EqualTo(NeutralLook.Surface));
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(NeutralLook.Text));
        });
    }

    private void Draw()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
        Assert.That(_widget, Is.GreaterThan(WidgetTree.Root));
    }
}
