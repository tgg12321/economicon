// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The rows a table and a list carry in a copy of the screen: the ones the last layout laid out, in the order
/// the widget shows them, with the source's row total and a page of rows past the visible ones read straight
/// from the source. Without them an agent reads a table as an empty box and has to guess what it holds.
/// </summary>
[TestFixture]
internal sealed class RowsInTheTreeTests
{
    private const int Screen = 100;
    private const int PixelSize = 2;
    private const int RowHeight = 20;
    private const int SourceRows = 9;
    private const int LongSourceRows = ScreenCopy.DefaultRowLimit + 10;
    private const long Frame = 5;

    private static readonly int[] ColumnWidths = [40, 40];
    private static readonly string[] Headers = ["name", "price"];
    private static readonly string[] Names =
        ["cloth", "ale", "iron", "salt", "wool", "oak", "tin", "rye", "wax"];

    private static readonly long[] Prices = [30, 50, 10, 70, 20, 90, 40, 80, 60];

    /// <summary>A name of 21 characters, which at two units a character is wider than a 40-unit column.</summary>
    private static readonly string[] ANameTooWideAndAShortOne = ["a very long good name", "ale"];

    private static readonly long[] TwoPrices = [30, 50];

    private WidgetTree _tree = null!;
    private ScreenCopy _copy = null!;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _tree.Restyle(Themes.Resolved(
            Themes.Style(WidgetTree.Table, $"\"wheelStep\": {{ \"pixels\": {RowHeight} }}")));
        _copy = new ScreenCopy();
    }

    private static IFontFace Face => new FixedAdvanceFontFace();

    [Test]
    public void Take_ATableTallerThanItsRows_GivesOnlyTheRowsItLaidOutAndTheWholeRowTotal()
    {
        var widget = AddATable(RowHeight * 4, Headers);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        // A header strip over three rows of room, and the whole source past them is still counted.
        Assert.Multiple(() =>
        {
            Assert.That(_copy.RowTotalOf(widget), Is.EqualTo(SourceRows));
            Assert.That(_copy.FirstRowOf(widget), Is.Zero);
            Assert.That(TheRowsOf(widget), Is.EqualTo("0:cloth,30 1:ale,50 2:iron,10"));
            Assert.That(_copy.NextRowOf(widget), Is.EqualTo(3));
        });
    }

    [Test]
    public void Take_ATableSortedByItsPrices_GivesItsRowsInThatOrder()
    {
        var widget = AddATable(RowHeight * 4, Headers);
        _tree.LayOut(Screen, Screen);
        _ = _tree.SortBy("goods", 1, 1_000);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        Assert.That(TheRowsOf(widget), Is.EqualTo("2:iron,10 4:wool,20 0:cloth,30"));
    }

    [Test]
    public void Take_ATableScrolledDownByAWheel_GivesTheRowsItNowShows()
    {
        var widget = AddATable(RowHeight * 4, Headers);
        _tree.LayOut(Screen, Screen);
        _ = _tree.ScrollBy("goods", -1, 1_000);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.FirstRowOf(widget), Is.EqualTo(1));
            Assert.That(TheRowsOf(widget), Is.EqualTo("1:ale,50 2:iron,10 3:salt,70"));
        });
    }

    [Test]
    public void Take_APageOfRowsPastTheVisibleOnes_ReadsThemFromTheSource()
    {
        var widget = AddATable(RowHeight * 4, Headers);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame, fromRow: 6);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.FirstRowOf(widget), Is.EqualTo(6));
            Assert.That(TheRowsOf(widget), Is.EqualTo("6:tin,40 7:rye,80 8:wax,60"));
            Assert.That(_copy.NextRowOf(widget), Is.Null);
        });
    }

    [Test]
    public void Take_APageOfRowsPastTheVisibleOnes_LaysNoRowOutAndLeavesTheScreenWhereItIs()
    {
        var widget = AddATable(RowHeight * 4, Headers);
        var table = _tree.StateOf<TableWidget>(widget);
        _tree.LayOut(Screen, Screen);
        var laidOutBefore = table.RowsLaidOut;

        _copy.Take(_tree, Frame, fromRow: 6);

        Assert.Multiple(() =>
        {
            Assert.That(table.RowsLaidOut, Is.EqualTo(laidOutBefore));
            Assert.That(table.ScrollOffset, Is.Zero);
            Assert.That(table.Cells[0].Row, Is.Zero, "the laid-out cells still hold the first row");
        });
    }

    [Test]
    public void Take_MoreRowsThanTheLimitAllows_HoldsTheLimitAndSaysWhereTheNextPageStarts()
    {
        var widget = AddATable(RowHeight * 4, Headers);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame, fromRow: 0, rowLimit: 2);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.RowsHeldOf(widget), Is.EqualTo(2));
            Assert.That(_copy.RowTotalOf(widget), Is.EqualTo(SourceRows));
            Assert.That(_copy.NextRowOf(widget), Is.EqualTo(2));
        });
    }

    [Test]
    public void Take_ATableShowingMoreRowsThanTheLimitAllows_HoldsTheLimitAndSaysWhereTheNextPageStarts()
    {
        // A table tall enough to lay every one of its rows out, read the way a default answer reads it: no
        // page is asked for, so the copy's own row limit is the only thing left to bound the answer.
        var widget = AddATallTable(LongSourceRows);
        _tree.LayOut(Screen, RowHeight * (LongSourceRows + 2));
        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(
                _tree.StateOf<TableWidget>(widget).RowsLaidOut,
                Is.EqualTo(LongSourceRows),
                "the table lays out more rows than one answer may carry");
            Assert.That(_copy.RowsHeldOf(widget), Is.EqualTo(ScreenCopy.DefaultRowLimit));
            Assert.That(_copy.RowTotalOf(widget), Is.EqualTo(LongSourceRows));
            Assert.That(_copy.FirstRowOf(widget), Is.Zero);
            Assert.That(_copy.RowNumberOf(widget, 0), Is.Zero);
            Assert.That(
                _copy.RowNumberOf(widget, ScreenCopy.DefaultRowLimit - 1),
                Is.EqualTo(ScreenCopy.DefaultRowLimit - 1));
            Assert.That(_copy.NextRowOf(widget), Is.EqualTo(ScreenCopy.DefaultRowLimit));
        });
    }

    [Test]
    public void Take_APageStartingPastTheLastRow_HoldsNoRowAndStillGivesTheTotal()
    {
        var widget = AddATable(RowHeight * 4, Headers);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame, fromRow: SourceRows);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.RowsHeldOf(widget), Is.Zero);
            Assert.That(_copy.RowTotalOf(widget), Is.EqualTo(SourceRows));
            Assert.That(_copy.NextRowOf(widget), Is.Null);
        });
    }

    /// <summary>
    /// How wide a cell's text came out is the one thing about a table a reader of the screen cannot work out
    /// for itself: it would have to lay the text out in the font the screen is drawn in to know whether the
    /// column holds it, as it would for a button's label (<see cref="ButtonType"/>).
    /// </summary>
    [Test]
    public void Take_ATableWhoseCellIsWiderThanItsColumn_SaysThatCellDoesNotHoldItsWholeText()
    {
        var widget = AddATableOfANameTooWide();
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.RowsAreTheOnesDrawn(widget), Is.True);
            Assert.That(_copy.CellHoldsItsWholeText(widget, 0, 0), Is.False, "the long name");
            Assert.That(_copy.CellHoldsItsWholeText(widget, 0, 1), Is.True, "its price");
            Assert.That(_copy.CellHoldsItsWholeText(widget, 1, 0), Is.True, "the short name");
        });
    }

    [Test]
    public void Take_APageOfRowsPastTheVisibleOnes_SaysNothingOfWhetherTheirCellsFit()
    {
        var widget = AddATable(RowHeight * 4, Headers);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame, fromRow: 6);

        // Those rows were never laid out, so nothing measured their text against a column.
        Assert.Multiple(() =>
        {
            Assert.That(_copy.RowsAreTheOnesDrawn(widget), Is.False);
            Assert.Throws<InvalidOperationException>(() => _copy.CellHoldsItsWholeText(widget, 0, 0));
        });
    }

    [Test]
    public void Take_AButton_CarriesNoRowsAtAll()
    {
        var widget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Height = RowHeight },
            new ButtonWidget("save", Face, PixelSize));
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.HasRows(widget), Is.False);
            Assert.That(_copy.RowTotalOf(widget), Is.Zero);
            Assert.That(_copy.RowsHeldOf(widget), Is.Zero);
        });
    }

    [Test]
    public void Take_AListOfOneColumn_GivesTheRowsItLaidOutToo()
    {
        var widget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.List),
            new WidgetLayout { Height = RowHeight * 2 },
            new ListWidget(new WrittenRows([Names]), RowHeight, Face, PixelSize),
            id: "rows");
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.RowTotalOf(widget), Is.EqualTo(SourceRows));
            Assert.That(TheRowsOf(widget), Is.EqualTo("0:cloth 1:ale"));
        });
    }

    [Test]
    public void Take_ARowLimitOutsideWhatOneCopyHolds_IsRefused()
    {
        AddATable(RowHeight * 4, Headers);
        _tree.LayOut(Screen, Screen);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => _copy.Take(_tree, Frame, rowLimit: ScreenCopy.LargestRowLimit + 1));
    }

    [Test]
    public void Take_AfterTheRowsChangedAndTheScreenWasCleared_StillAnswersTheRowsItTook()
    {
        var values = new[] { "cloth", "ale", "iron" };
        var source = new WrittenRows([values]);
        var widget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.List),
            new WidgetLayout { Height = RowHeight * 2 },
            new ListWidget(source, RowHeight, Face, PixelSize),
            id: "rows");
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        // A copy answers from itself, so the frame may write new values in and rebuild the screen while the
        // copy is being written out.
        values[0] = "something else";
        source.Changed(0, values.Length);
        _tree.Clear();

        Assert.That(Rows.Of(_copy, widget), Is.EqualTo("0:cloth 1:ale"));
    }

    [Test]
    public void Take_AWidgetWhereTheLastCopyHeldATable_CarriesNoneOfThatTablesRows()
    {
        AddATable(RowHeight * 4, Headers);
        _tree.LayOut(Screen, Screen);
        _copy.Take(_tree, Frame);

        // The same copy taken again, over a screen whose widget at that place holds no rows at all: a copy
        // writes over what the last one held, so a row it does not take must not read as one it did.
        var plain = new WidgetTree();
        var widget = plain.Add(
            WidgetTree.Root,
            plain.KindFor(WidgetTree.Button),
            new WidgetLayout { Height = RowHeight },
            new ButtonWidget("save", Face, PixelSize));
        plain.LayOut(Screen, Screen);
        _copy.Take(plain, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(_copy.HasRows(widget), Is.False);
            Assert.That(_copy.RowsHeldOf(widget), Is.Zero);
            Assert.That(_copy.RowTotalOf(widget), Is.Zero);
            Assert.That(_copy.ColumnCountOf(widget), Is.Zero);
            Assert.That(_copy.NextRowOf(widget), Is.Null);
        });
    }

    [Test]
    public void Take_AModsOwnKindOfRows_GivesThemInTheOrderThatKindShowsThem()
    {
        var tree = new WidgetTree(LedgerType.RegisteredBesideTheEngines());
        var widget = tree.Add(
            WidgetTree.Root,
            tree.KindFor(LedgerType.Ledger),
            new WidgetLayout { Height = RowHeight },
            new LedgerRows(new WrittenRows([Names])),
            id: "ledger");
        tree.LayOut(Screen, Screen);
        _copy.Take(tree, Frame);

        // The kind shows its source's last row first, which is the order a reader of the screen must get.
        Assert.Multiple(() =>
        {
            Assert.That(_copy.RowTotalOf(widget), Is.EqualTo(SourceRows));
            Assert.That(Rows.Of(_copy, widget), Is.EqualTo("8:wax 7:rye"));
        });
    }

    [Test]
    public void Take_AModsOwnKindScrolledByItsWheel_GivesTheRowsItNowShows()
    {
        var tree = new WidgetTree(LedgerType.RegisteredBesideTheEngines());
        var widget = tree.Add(
            WidgetTree.Root,
            tree.KindFor(LedgerType.Ledger),
            new WidgetLayout { Height = RowHeight },
            new LedgerRows(new WrittenRows([Names])),
            id: "ledger");
        tree.LayOut(Screen, Screen);

        var refusal = tree.ScrollBy("ledger", -2, 1_000);
        _copy.Take(tree, Frame);

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.None));
            Assert.That(_copy.FirstRowOf(widget), Is.EqualTo(2));
            Assert.That(Rows.Of(_copy, widget), Is.EqualTo("6:tin 5:oak"));
        });
    }

    private int AddATable(int height, string[] headers) =>
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Height = height },
            new TableWidget(
                new WrittenRows([Names, Prices]), ColumnWidths, RowHeight, Face, PixelSize, headers),
            id: "goods");

    // Two rows, the first of them named by more characters than its column is wide.
    private int AddATableOfANameTooWide() =>
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Height = RowHeight * 3 },
            new TableWidget(
                new WrittenRows([ANameTooWideAndAShortOne, TwoPrices]),
                ColumnWidths,
                RowHeight,
                Face,
                PixelSize,
                Headers),
            id: "goods");

    // A table with room for every one of a source longer than a copy's default row limit, whose rows carry
    // their own place so a reader can tell which of them an answer held.
    private int AddATallTable(int rows)
    {
        var places = new long[rows];
        for (var row = 0; row < rows; row++)
        {
            places[row] = row;
        }

        return _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Height = RowHeight * (rows + 1) },
            new TableWidget(
                new WrittenRows([places, places]), ColumnWidths, RowHeight, Face, PixelSize, Headers),
            id: "manyGoods");
    }

    // Every row one widget carries, as "<source row>:<cell>,<cell>", in the order the copy holds them.
    private string TheRowsOf(int widget) => Rows.Of(_copy, widget);
}
