// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A cell's text is drawn inside its own column and nowhere else. A value wider than the column it sits in
/// keeps its whole width, so the glyphs past the column's edge are drawn over the column beside it unless the
/// run is clipped to the column: that is what the upgrades screen showed of 'bigger batches' over the costs
/// (work/idle-game-polish/progress.md, T8).
/// </summary>
[TestFixture]
internal sealed class TableCellClipTests
{
    private const int RowHeight = 20;
    private const int PixelSize = 6;
    private const int ScreenWidth = 180;
    private const int ScreenHeight = 60;

    /// <summary>Twenty-one characters at six units each, which no column of this table is wide enough for.</summary>
    private const string LongerThanItsColumn = "A very long good name";

    private static readonly int[] ColumnWidths = [80, 40, 60];
    private static readonly string[] Names = [LongerThanItsColumn, "Iron", "Cloth"];
    private static readonly long[] Stock = [120L, 4L, 0L];
    private static readonly string[] Notes = ["a", "b", "c"];
    private static readonly string[] OneLongName = [LongerThanItsColumn];
    private static readonly int[] OneColumn = [80];

    private static readonly TableTints Tints = new(
        new Rgba(10, 20, 30, 255), new Rgba(40, 50, 60, 255), new Rgba(70, 80, 90, 255),
        new Rgba(100, 110, 120, 255),
        new Rgba(130, 140, 150, 255),
        new Rgba(160, 170, 180, 255),
        new Rgba(190, 200, 210, 255));

    private TableWidget _table = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;

    [SetUp]
    public void SetUp()
    {
        _table = new TableWidget(
            new WrittenRows([Names, Stock, Notes]),
            ColumnWidths,
            RowHeight,
            new FixedAdvanceFontFace(),
            PixelSize);
        _tree = new WidgetTree();
        Trees.WithTable(_tree, _table);
        _list = new UiDrawList(
            new DrawQuad[32], new DrawGlyphRun[32], new LaidOutGlyph[32 * TableWidget.CharactersPerCell]);
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
    }

    [Test]
    public void WriteDrawList_ACellWiderThanItsColumn_DrawsItUnderAClipOfThatColumnAlone()
    {
        _table.WriteDrawList(_list, Tints);

        Assert.That(ClipOfTheRun(0), Is.EqualTo(new LaidOutRect(0, 0, 80, ScreenHeight)));
    }

    [Test]
    public void WriteDrawList_AColumnWhoseValuesAllFit_IsDrawnUnderTheTablesOwnClip()
    {
        _table.WriteDrawList(_list, Tints);

        Assert.Multiple(() =>
        {
            Assert.That(ClipOfTheRun(0), Is.EqualTo(new LaidOutRect(0, 0, 80, ScreenHeight)), "the name column");
            Assert.That(ClipOfTheRun(3), Is.EqualTo(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight)), "the stock column");
            Assert.That(ClipOfTheRun(6), Is.EqualTo(new LaidOutRect(0, 0, ScreenWidth, ScreenHeight)), "the price column");
        });
    }

    /// <summary>
    /// A renderer starts a batch wherever the clip moves, so the runs are written column by column: a table
    /// of any number of rows costs one clip change per column too narrow for what it holds, and not one per cell.
    /// A column whose values fit changes nothing: a change for every column of every table drew the 2,000
    /// widgets of <c>presentation:widgets-load</c> 17 % slower.
    /// </summary>
    [Test]
    public void WriteDrawList_ATableWithOneColumnTooNarrow_MovesTheClipForThatColumnAlone()
    {
        _table.WriteDrawList(_list, Tints);

        Assert.That(ClipChanges(), Is.EqualTo(2));
    }

    /// <summary>
    /// A column's clip is the column cut down by the clip the tree gave the table, so a container that shows
    /// only part of the table does not have its own edge widened back out to the column's.
    /// </summary>
    [Test]
    public void WriteDrawList_ATableInAContainerNarrowerThanItself_ClipsItsColumnToWhatTheContainerShows()
    {
        var tree = new WidgetTree();
        var scroll = tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Scroll),
            new WidgetLayout { Grow = 1, Padding = new Padding { Right = ScreenWidth - 60 } });
        var table = new TableWidget(
            new WrittenRows([OneLongName]), OneColumn, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        Trees.TableIn(tree, scroll, table);
        tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(tree.RectangleOf(WidgetTree.Root));

        table.WriteDrawList(_list, Tints);

        Assert.That(ClipOfTheRun(0), Is.EqualTo(new LaidOutRect(0, 0, 60, ScreenHeight)));
    }

    private LaidOutRect ClipOfTheRun(int run) => _list.Clips[_list.GlyphRuns[run].Clip];

    private int ClipChanges()
    {
        var changes = 0;
        var clip = _list.GlyphRuns[0].Clip;
        foreach (var run in _list.GlyphRuns)
        {
            if (run.Clip != clip)
            {
                clip = run.Clip;
                changes++;
            }
        }

        return changes + 1;
    }
}
