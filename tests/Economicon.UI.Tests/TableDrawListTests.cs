// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a laid-out table writes into a draw list: a background quad and a box quad per cell for every visible
/// row, then one glyph run per cell that has text, all in draw order, in the caller's own buffers.
/// </summary>
public class TableDrawListTests
{
    private const int RowHeight = 20;
    private const int PixelSize = 6;
    private const int FirstBaseline = 2 * PixelSize;
    private const int RowWidth = 180;

    // The one clip these tests write under: the whole screen the tree was laid out in.
    private const int TheFrame = 0;

    private static readonly int[] ColumnWidths = [80, 40, 60];
    private static readonly string[] Names = ["Grain", "Iron", "Cloth", "Wine", "", "Salt"];
    private static readonly long[] Stock = [120L, 4L, 0L, 77L, -12L, long.MinValue];

    private static readonly Fixed64[] Prices =
    [
        Fixed64.FromRaw(1L << 32),
        Fixed64.FromRaw(3L << 31),
        Fixed64.FromRaw(0L),
        Fixed64.FromRaw(5L << 32),
        Fixed64.FromRaw(-(1L << 31)),
        Fixed64.FromRaw(3L),
    ];

    private static readonly TableTints Tints = new(
        new Rgba(10, 20, 30, 255), new Rgba(40, 50, 60, 255), new Rgba(70, 80, 90, 255),
        new Rgba(100, 110, 120, 255),
        new Rgba(130, 140, 150, 255),
        new Rgba(160, 170, 180, 255),
        new Rgba(190, 200, 210, 255));

    private WrittenRows _rows = null!;
    private TableWidget _table = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;

    [SetUp]
    public void SetUp()
    {
        _rows = new WrittenRows([Names, Stock, Prices]);
        _table = new TableWidget(_rows, ColumnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);
        _tree = new WidgetTree();
        Trees.WithTable(_tree, _table);
        _list = NewList();
    }

    [Test]
    public void WriteDrawList_ATableAtTheTopOfItsRows_WritesEveryRowsBackgroundThenItsCellBoxes()
    {
        LayOutAndStartFrame(RowWidth, 60);

        _table.WriteDrawList(_list, Tints);

        Assert.That(_list.Quads.ToArray(), Is.EqualTo(new DrawQuad[]
        {
            new(new LaidOutRect(0, 0, RowWidth, 20), Tints.RowBackground, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            new(new LaidOutRect(0, 0, 80, 20), Tints.CellBox, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            new(new LaidOutRect(80, 0, 40, 20), Tints.CellBox, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            new(new LaidOutRect(120, 0, 60, 20), Tints.CellBox, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            new(new LaidOutRect(0, 20, RowWidth, 20), Tints.RowBackground, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            new(new LaidOutRect(0, 20, 80, 20), Tints.CellBox, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            new(new LaidOutRect(80, 20, 40, 20), Tints.CellBox, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            new(new LaidOutRect(120, 20, 60, 20), Tints.CellBox, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            new(new LaidOutRect(0, 40, RowWidth, 20), Tints.RowBackground, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            new(new LaidOutRect(0, 40, 80, 20), Tints.CellBox, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            new(new LaidOutRect(80, 40, 40, 20), Tints.CellBox, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            new(new LaidOutRect(120, 40, 60, 20), Tints.CellBox, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
        }));
    }

    [Test]
    public void WriteDrawList_ATableAtTheTopOfItsRows_WritesOneGlyphRunPerCellInRowThenColumnOrder()
    {
        LayOutAndStartFrame(RowWidth, 60);

        _table.WriteDrawList(_list, Tints);

        Assert.That(_list.GlyphRuns.ToArray(), Is.EqualTo(new DrawGlyphRun[]
        {
            new(0, 0, 0, 5, PixelSize, Tints.Text, TheFrame, UiDrawList.GlyphPages, UiDrawList.TheScreen),
            new(80, 0, 5, 3, PixelSize, Tints.Text, TheFrame, UiDrawList.GlyphPages, UiDrawList.TheScreen),
            new(120, 0, 8, 12, PixelSize, Tints.Text, TheFrame, UiDrawList.GlyphPages, UiDrawList.TheScreen),
            new(0, 20, 20, 4, PixelSize, Tints.Text, TheFrame, UiDrawList.GlyphPages, UiDrawList.TheScreen),
            new(80, 20, 24, 1, PixelSize, Tints.Text, TheFrame, UiDrawList.GlyphPages, UiDrawList.TheScreen),
            new(120, 20, 25, 12, PixelSize, Tints.Text, TheFrame, UiDrawList.GlyphPages, UiDrawList.TheScreen),
            new(0, 40, 37, 5, PixelSize, Tints.Text, TheFrame, UiDrawList.GlyphPages, UiDrawList.TheScreen),
            new(80, 40, 42, 1, PixelSize, Tints.Text, TheFrame, UiDrawList.GlyphPages, UiDrawList.TheScreen),
            new(120, 40, 43, 12, PixelSize, Tints.Text, TheFrame, UiDrawList.GlyphPages, UiDrawList.TheScreen),
        }));
    }

    [Test]
    public void WriteDrawList_ARunsGlyphs_AreTheCellsOwnGlyphsCopiedIntoTheList()
    {
        LayOutAndStartFrame(RowWidth, 60);

        _table.WriteDrawList(_list, Tints);

        var face = new FixedAdvanceFontFace();
        var run = _list.GlyphRuns[3];
        Assert.Multiple(() =>
        {
            Assert.That(_list.Glyphs.Length, Is.EqualTo(55));
            Assert.That(_list.Glyphs.Slice(0, 5).ToArray(), Is.EqualTo(new LaidOutGlyph[]
            {
                new(face.GlyphFor('G'), 0, FirstBaseline),
                new(face.GlyphFor('r'), PixelSize, FirstBaseline),
                new(face.GlyphFor('a'), 2 * PixelSize, FirstBaseline),
                new(face.GlyphFor('i'), 3 * PixelSize, FirstBaseline),
                new(face.GlyphFor('n'), 4 * PixelSize, FirstBaseline),
            }));
            Assert.That(_list.Glyphs.Slice(run.FirstGlyph, run.GlyphCount).ToArray(), Is.EqualTo(new LaidOutGlyph[]
            {
                new(face.GlyphFor('I'), 0, FirstBaseline),
                new(face.GlyphFor('r'), PixelSize, FirstBaseline),
                new(face.GlyphFor('o'), 2 * PixelSize, FirstBaseline),
                new(face.GlyphFor('n'), 3 * PixelSize, FirstBaseline),
            }));
        });
    }

    [Test]
    public void WriteDrawList_ACellWhoseValueIsAnEmptyString_WritesNoGlyphRunForIt()
    {
        LayOutAndStartFrame(RowWidth, 6 * RowHeight);

        _table.WriteDrawList(_list, Tints);

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads.Length, Is.EqualTo(6 * 4));
            Assert.That(_list.GlyphRuns.Length, Is.EqualTo((6 * 3) - 1));
        });
    }

    [Test]
    public void WriteDrawList_AgainFromAnUnchangedTree_WritesAnIdenticalList()
    {
        LayOutAndStartFrame(RowWidth, 60);
        _table.WriteDrawList(_list, Tints);
        var again = NewList();

        _tree.LayOut(RowWidth, 60);
        again.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _table.WriteDrawList(again, Tints);

        Assert.Multiple(() =>
        {
            Assert.That(again.Quads.ToArray(), Is.EqualTo(_list.Quads.ToArray()));
            Assert.That(again.GlyphRuns.ToArray(), Is.EqualTo(_list.GlyphRuns.ToArray()));
            Assert.That(again.Glyphs.ToArray(), Is.EqualTo(_list.Glyphs.ToArray()));
        });
    }

    [Test]
    public void WriteDrawList_AfterAScrollByARow_MovesTheRowsThatStayedUpByARow()
    {
        LayOutAndStartFrame(RowWidth, 60);
        _table.WriteDrawList(_list, Tints);
        var quadsBefore = _list.Quads.ToArray();

        _table.ScrollOffset = RowHeight;
        LayOutAndStartFrame(RowWidth, 60);
        _table.WriteDrawList(_list, Tints);

        Assert.Multiple(() =>
        {
            // Rows 1 and 2 are still drawn, a row higher up; row 0 left the area and row 3 took its place.
            Assert.That(_list.Quads.Slice(0, 8).ToArray(), Is.EqualTo(MovedUpByARow(quadsBefore[4..])));
            Assert.That(_list.Quads.Slice(8, 4).ToArray(), Is.EqualTo(new DrawQuad[]
            {
                new(new LaidOutRect(0, 40, RowWidth, 20), Tints.RowBackground, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
                new(new LaidOutRect(0, 40, 80, 20), Tints.CellBox, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
                new(new LaidOutRect(80, 40, 40, 20), Tints.CellBox, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
                new(new LaidOutRect(120, 40, 60, 20), Tints.CellBox, TheFrame, UiDrawList.NoTexture, UiDrawList.TheScreen),
            }));
        });
    }

    [Test]
    public void WriteDrawList_AfterAScrollByARow_KeepsTheGlyphsOfTheRowsThatStayed()
    {
        LayOutAndStartFrame(RowWidth, 60);
        _table.WriteDrawList(_list, Tints);
        var glyphsBefore = _list.Glyphs[20..].ToArray();

        _table.ScrollOffset = RowHeight;
        LayOutAndStartFrame(RowWidth, 60);
        _table.WriteDrawList(_list, Tints);

        Assert.Multiple(() =>
        {
            // The runs of rows 1 and 2 moved up a row; their glyphs, which are cell-relative, did not move.
            Assert.That(_list.GlyphRuns[0], Is.EqualTo(new DrawGlyphRun(0, 0, 0, 4, PixelSize, Tints.Text, TheFrame, UiDrawList.GlyphPages, UiDrawList.TheScreen)));
            Assert.That(_list.GlyphRuns[5], Is.EqualTo(new DrawGlyphRun(120, 20, 23, 12, PixelSize, Tints.Text, TheFrame, UiDrawList.GlyphPages, UiDrawList.TheScreen)));
            Assert.That(_list.Glyphs.Slice(0, glyphsBefore.Length).ToArray(), Is.EqualTo(glyphsBefore));
        });
    }

    [Test]
    public void WriteDrawList_AListWithTooLittleRoomForTheQuads_SaysWhatItHoldsAndWhatTheTableNeeds()
    {
        LayOutAndStartFrame(RowWidth, 60);
        var small = new UiDrawList(new DrawQuad[11], new DrawGlyphRun[9], new LaidOutGlyph[9 * 32]);
        small.StartFrame(_tree.RectangleOf(WidgetTree.Root));

        Assert.That(
            () => _table.WriteDrawList(small, Tints),
            Throws.InstanceOf<ArgumentException>().With.Message.Contains("11 more quads").And.Message.Contains("12"));
    }

    [Test]
    public void WriteDrawList_AListWithTooLittleRoomForTheGlyphRuns_SaysWhatItHoldsAndWhatTheTableNeeds()
    {
        LayOutAndStartFrame(RowWidth, 60);
        var small = new UiDrawList(new DrawQuad[12], new DrawGlyphRun[8], new LaidOutGlyph[9 * 32]);
        small.StartFrame(_tree.RectangleOf(WidgetTree.Root));

        Assert.That(
            () => _table.WriteDrawList(small, Tints),
            Throws.InstanceOf<ArgumentException>().With.Message.Contains("8 more glyph runs"));
    }

    [Test]
    public void WriteDrawList_AListWithTooLittleRoomForTheGlyphs_SaysWhatItHoldsAndWhatTheTableNeeds()
    {
        LayOutAndStartFrame(RowWidth, 60);
        var small = new UiDrawList(new DrawQuad[12], new DrawGlyphRun[9], new LaidOutGlyph[31]);
        small.StartFrame(_tree.RectangleOf(WidgetTree.Root));

        Assert.That(
            () => _table.WriteDrawList(small, Tints),
            Throws.InstanceOf<ArgumentException>().With.Message.Contains("31 more glyphs"));
    }

    [Test]
    public void WriteDrawList_TwiceWithoutStartingAFrame_AppendsToTheList()
    {
        LayOutAndStartFrame(RowWidth, 60);

        _table.WriteDrawList(_list, Tints);
        _table.WriteDrawList(_list, Tints);

        // A tree writes every widget it draws into the one list, so a write never clears what is already there.
        Assert.That(_list.Quads.Length, Is.EqualTo(24));
    }

    [Test]
    public void StartFrame_AListAlreadyWrittenOnce_WritesTheNextFrameFromTheStartOfTheBuffers()
    {
        LayOutAndStartFrame(RowWidth, 60);
        _table.WriteDrawList(_list, Tints);
        var quadsBefore = _list.Quads.ToArray();

        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _table.WriteDrawList(_list, Tints);

        Assert.That(_list.Quads.ToArray(), Is.EqualTo(quadsBefore));
    }

    [Test]
    public void WriteDrawList_ATableOfRowsWithNoColumns_WritesNothing()
    {
        var table = new TableWidget(new RowsWithNoColumns(), [], RowHeight, new FixedAdvanceFontFace(), PixelSize);
        var tree = new WidgetTree();
        Trees.WithTable(tree, table);
        tree.LayOut(RowWidth, 60);
        _list.StartFrame(tree.RectangleOf(WidgetTree.Root));

        table.WriteDrawList(_list, Tints);

        Assert.Multiple(() =>
        {
            // The rows are there, so a background quad across no columns would be a quad of no width.
            Assert.That(table.RowsLaidOut, Is.EqualTo(3));
            Assert.That(_list.Quads.Length, Is.Zero);
            Assert.That(_list.GlyphRuns.Length, Is.Zero);
        });
    }

    private static DrawQuad[] MovedUpByARow(DrawQuad[] quads)
    {
        var moved = new DrawQuad[quads.Length];
        for (var quad = 0; quad < quads.Length; quad++)
        {
            var rectangle = quads[quad].Rectangle;
            moved[quad] = quads[quad] with
            {
                Rectangle = rectangle with { Y = rectangle.Y - RowHeight },
            };
        }

        return moved;
    }

    /// <summary>Lays the tree out and starts the frame that is drawn from it, as a host does each frame.</summary>
    private void LayOutAndStartFrame(int width, int height)
    {
        _tree.LayOut(width, height);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
    }

    private static UiDrawList NewList() =>
        new(new DrawQuad[32], new DrawGlyphRun[32], new LaidOutGlyph[32 * TableWidget.CharactersPerCell]);

    /// <summary>A source of rows that hold nothing: the table has rows to lay out and no cell in them.</summary>
    private sealed class RowsWithNoColumns : RowSource
    {
        public override int RowCount => 3;

        public override int ColumnCount => 0;

        protected override ColumnKind KindOfColumn(int column) => throw new NotSupportedException();

        protected override ReadOnlySpan<char> TextOf(int row, int column) => throw new NotSupportedException();

        protected override long WholeOf(int row, int column) => throw new NotSupportedException();

        protected override Fixed64 FixedPointOf(int row, int column) => throw new NotSupportedException();
    }
}
