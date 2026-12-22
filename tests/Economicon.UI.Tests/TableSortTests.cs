// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CsCheck;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The order a sorted table shows its rows in: the order a reference sort gives for every column kind both
/// ways, ties broken by the row number every run, and the source's own rows left where they were. A sort
/// that drifted from the reference order, or that broke ties by whatever order it happened to start from, is
/// what these catch, and it would show up as rows jumping about between two sorts of the same values.
/// </summary>
public class TableSortTests
{
    private const int RowHeight = 24;
    private const int AreaWidth = 960;

    /// <summary>Five rows exactly, so the rows a layout shows are a short list a test can write out.</summary>
    private const int AreaHeight = 120;
    private const int VisibleRows = AreaHeight / RowHeight;

    private const int PixelSize = 8;
    private const int TextColumn = 0;
    private const int WholeColumn = 1;
    private const int FixedPointColumn = 2;

    /// <summary>Few enough values over the rows below that every sort meets long runs of ties.</summary>
    private const ulong DistinctValues = 12;

    /// <summary>Enough rows over <see cref="DistinctValues"/> values that every tie group is long.</summary>
    private const int TiedRows = 200;

    private static readonly int[] ColumnWidths = [320, 320, 320];
    private static readonly int[] TwoColumns = [320, 320];
    private static readonly int[] OneColumn = [320];

    private static readonly int[] SixRowsInSourceOrder = [0, 1, 2, 3, 4, 5];
    private static readonly int[] TheFirstFiveRows = [0, 1, 2, 3, 4];
    private static readonly int[] TheLastFiveRows = [195, 196, 197, 198, 199];
    private static readonly string[] TheFirstFiveCounts = ["0", "1", "2", "3", "4"];
    private static readonly string[] TheLastFiveCounts = ["-5", "-4", "-3", "-2", "-1"];
    private static readonly int[] TheLastFiveRowsBackwards = [199, 198, 197, 196, 195];
    private static readonly int[] TheOnlyRow = [0];
    private static readonly string[] TheOnlyRowsText = ["42"];

    /// <summary>Repeated and of different lengths, so a text sort meets both ties and a shared prefix.</summary>
    private static readonly string[] Goods = ["Grain", "Iron ore", "Coal", "Grain", "Timber", "Iron", "Coal"];

    private static readonly Gen<(int RowCount, int Column, int Seed, bool Descending)> AnySource =
        Gen.Select(Gen.Int[0, 60], Gen.Int[0, 2], Gen.Int[1, 1_000_000], Gen.Bool);

    [TestCase(TextColumn, SortDirection.Ascending, TestName = "SortBy_TextAscending_GivesTheOrderOfAReferenceSort")]
    [TestCase(TextColumn, SortDirection.Descending, TestName = "SortBy_TextDescending_GivesTheOrderOfAReferenceSort")]
    [TestCase(WholeColumn, SortDirection.Ascending, TestName = "SortBy_WholeNumbersAscending_GivesTheOrderOfAReferenceSort")]
    [TestCase(WholeColumn, SortDirection.Descending, TestName = "SortBy_WholeNumbersDescending_GivesTheOrderOfAReferenceSort")]
    [TestCase(FixedPointColumn, SortDirection.Ascending, TestName = "SortBy_FixedPointAscending_GivesTheOrderOfAReferenceSort")]
    [TestCase(FixedPointColumn, SortDirection.Descending, TestName = "SortBy_FixedPointDescending_GivesTheOrderOfAReferenceSort")]
    public void SortBy_AColumnOfOneKindOneWay_GivesTheOrderOfAReferenceSort(int column, SortDirection direction)
    {
        var rows = Built(500, 7);
        var table = Table(rows, ColumnWidths);

        table.SortBy(column, direction);

        Assert.That(table.SortedRows.ToArray(), Is.EqualTo(ReferenceOrder(rows, column, direction)));
    }

    [Test]
    public void SortBy_AnyGeneratedSource_GivesTheOrderOfAReferenceSort() =>
        AnySource.Sample(
            source =>
            {
                var direction = source.Descending ? SortDirection.Descending : SortDirection.Ascending;
                var rows = Built(source.RowCount, source.Seed);
                var table = Table(rows, ColumnWidths);
                table.SortBy(source.Column, direction);
                return table.SortedRows.ToArray()
                    .SequenceEqual(ReferenceOrder(rows, source.Column, direction));
            },
            iter: 200);

    [Test]
    public void SortBy_ANewTable_StartsInTheSourcesOwnRowOrder()
    {
        var table = Table(Built(6, 1), ColumnWidths);

        Assert.Multiple(() =>
        {
            Assert.That(table.SortedColumn, Is.EqualTo(TableWidget.SourceOrder));
            Assert.That(table.SortedRows.ToArray(), Is.EqualTo(SixRowsInSourceOrder));
        });
    }

    [Test]
    public void SortBy_AColumn_LeavesTheSourcesOwnRowOrderUntouched()
    {
        var rows = Built(200, 11);
        var before = ValuesInSourceOrder(rows);
        var table = Table(rows, ColumnWidths);

        table.SortBy(WholeColumn, SortDirection.Descending);

        Assert.That(ValuesInSourceOrder(rows), Is.EqualTo(before));
    }

    [TestCase(SortDirection.Ascending, new[] { 1, 3, 0, 2, 4 }, TestName = "SortBy_TiedValuesAscending_PutsTheTiedRowsInSourceRowOrder")]
    [TestCase(SortDirection.Descending, new[] { 0, 2, 4, 1, 3 }, TestName = "SortBy_TiedValuesDescending_PutsTheTiedRowsInSourceRowOrder")]
    public void SortBy_TiedValues_PutsTheTiedRowsInSourceRowOrder(SortDirection direction, int[] order)
    {
        var table = Table(new WrittenRows([new long[] { 5, 1, 5, 1, 5 }]), OneColumn);

        table.SortBy(0, direction);

        Assert.That(table.SortedRows.ToArray(), Is.EqualTo(order));
    }

    [Test]
    public void SortBy_ASourceOfManyEqualValuesSortedAgainAndAgain_GivesTheIdenticalOrderEveryTime()
    {
        var table = Table(Built(500, 3), ColumnWidths);
        table.SortBy(WholeColumn, SortDirection.Descending);
        var first = table.SortedRows.ToArray();

        table.SortBy(WholeColumn, SortDirection.Descending);
        var again = table.SortedRows.ToArray();

        // Sorting by another column resets the order to the source's own, so stability alone reproduces the
        // source order here; the tie-break itself is what the test below, which sorts one column twice over
        // changed values, is for.
        table.SortBy(TextColumn, SortDirection.Ascending);
        table.SortBy(WholeColumn, SortDirection.Descending);

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.EqualTo(first));
            Assert.That(table.SortedRows.ToArray(), Is.EqualTo(first));
        });
    }

    /// <summary>
    /// Sorting the same column again starts from the order the last sort left behind, so the tie-break has to
    /// be the row number. Without it the merge is still stable, and every tie group would come out in the
    /// order the previous sort put it in: that order ranks the rows by the values they held before the
    /// change, so rows jump about between two sorts of the same column.
    /// </summary>
    [TestCase(TextColumn, SortDirection.Ascending)]
    [TestCase(TextColumn, SortDirection.Descending)]
    [TestCase(WholeColumn, SortDirection.Ascending)]
    [TestCase(WholeColumn, SortDirection.Descending)]
    public void SortBy_TheSameColumnAgainOverChangedValues_BreaksTiesByTheRow(
        int column, SortDirection direction)
    {
        var goods = new string[TiedRows];
        var wholes = new long[TiedRows];
        MadeGeneration(1, goods, wholes);
        var rows = new WrittenRows([goods, wholes]);
        var table = Table(rows, TwoColumns);
        table.SortBy(column, direction);

        MadeGeneration(2, goods, wholes);
        rows.Changed(0, TiedRows);
        table.SortBy(column, direction);

        Assert.That(table.SortedRows.ToArray(), Is.EqualTo(ReferenceOrder(rows, column, direction)));
    }

    [Test]
    public void SortBy_ASourceRebuiltFromTheSameSeed_GivesTheIdenticalOrder()
    {
        var first = Table(Built(500, 29), ColumnWidths);
        var again = Table(Built(500, 29), ColumnWidths);

        first.SortBy(TextColumn, SortDirection.Ascending);
        again.SortBy(TextColumn, SortDirection.Ascending);

        Assert.That(again.SortedRows.ToArray(), Is.EqualTo(first.SortedRows.ToArray()));
    }

    [Test]
    public void LayOut_ASortedTable_ShowsTheFirstRowsOfTheSortedOrderAndTheirText()
    {
        var rows = Built(200, 5);
        var table = Table(rows, ColumnWidths);
        var tree = TreeOf(table);
        table.SortBy(WholeColumn, SortDirection.Descending);
        var order = ReferenceOrder(rows, WholeColumn, SortDirection.Descending).Take(VisibleRows).ToArray();

        tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(table.RowsLaidOut, Is.EqualTo(VisibleRows));
            Assert.That(RowsShown(table, ColumnWidths.Length), Is.EqualTo(order));
            Assert.That(TextShown(table, ColumnWidths.Length, WholeColumn), Is.EqualTo(WholeTextOf(rows, order)));
        });
    }

    [Test]
    public void SortBy_AfterAChangedRangeMovedRowsAcrossTheView_ShowsTheRowsAndTextOfASortOverTheNewValues()
    {
        var wholes = Counting(200);
        var rows = new WrittenRows([wholes]);
        var table = Table(rows, OneColumn);
        var tree = TreeOf(table);
        table.SortBy(0, SortDirection.Ascending);
        tree.LayOut(AreaWidth, AreaHeight);
        var before = RowsShown(table, OneColumn.Length);
        var textBefore = TextShown(table, OneColumn.Length, 0);

        // The last five rows take the smallest values there are, so they move the length of the order into
        // the view and the five that were showing move out of it.
        MadeSmallest(wholes);
        rows.Changed(wholes.Length - VisibleRows, VisibleRows);
        table.SortBy(0, SortDirection.Ascending);
        tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(TheFirstFiveRows));
            Assert.That(textBefore, Is.EqualTo(TheFirstFiveCounts));
            Assert.That(RowsShown(table, OneColumn.Length), Is.EqualTo(TheLastFiveRows));
            Assert.That(
                TextShown(table, OneColumn.Length, 0),
                Is.EqualTo(TheLastFiveCounts));
        });
    }

    [Test]
    public void LayOut_AfterTheSourceGrewUnderASort_OrdersTheRowsItNowHas()
    {
        var rows = new CountedRows(VisibleRows);
        var table = Table(rows, OneColumn);
        var tree = TreeOf(table);
        table.SortBy(0, SortDirection.Descending);
        tree.LayOut(AreaWidth, AreaHeight);

        rows.HeldRows = 200;
        tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(table.SortedRows.Length, Is.EqualTo(200));
            Assert.That(RowsShown(table, OneColumn.Length), Is.EqualTo(TheLastFiveRowsBackwards));
        });
    }

    /// <summary>
    /// Sorting the same column the same way again reuses the order it left behind, which only holds the rows
    /// the source had then. A source that grew since has to start from its own order instead, or the rows the
    /// order never covered are sorted as whatever the grown room holds and some rows appear twice while
    /// others are lost.
    /// </summary>
    [Test]
    public void SortBy_TheSameColumnAfterTheSourceGrew_OrdersEveryRowExactlyOnce()
    {
        var rows = new CountedRows(VisibleRows);
        var table = Table(rows, OneColumn);
        table.SortBy(0, SortDirection.Descending);

        rows.HeldRows = TiedRows;
        table.SortBy(0, SortDirection.Descending);

        Assert.Multiple(() =>
        {
            Assert.That(table.SortedRows.Length, Is.EqualTo(TiedRows));
            Assert.That(table.SortedRows.ToArray().Order(), Is.EqualTo(Enumerable.Range(0, TiedRows)));
        });
    }

    [Test]
    public void SortBy_AnEmptySource_LeavesNothingToShow()
    {
        var table = Table(new WrittenRows([Array.Empty<long>()]), OneColumn);
        var tree = TreeOf(table);

        table.SortBy(0, SortDirection.Descending);
        tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(table.SortedRows.Length, Is.Zero);
            Assert.That(table.RowsLaidOut, Is.Zero);
        });
    }

    [Test]
    public void SortBy_ASourceOfOneRow_ShowsThatRow()
    {
        var table = Table(new WrittenRows([new long[] { 42 }]), OneColumn);
        var tree = TreeOf(table);

        table.SortBy(0, SortDirection.Descending);
        tree.LayOut(AreaWidth, AreaHeight);

        Assert.Multiple(() =>
        {
            Assert.That(table.SortedRows.ToArray(), Is.EqualTo(TheOnlyRow));
            Assert.That(table.RowsLaidOut, Is.EqualTo(1));
            Assert.That(TextShown(table, OneColumn.Length, 0), Is.EqualTo(TheOnlyRowsText));
        });
    }

    [TestCase(-1)]
    [TestCase(3)]
    public void SortBy_AColumnTheSourceDoesNotHave_Throws(int column)
    {
        var table = Table(Built(10, 1), ColumnWidths);

        Assert.That(
            () => table.SortBy(column, SortDirection.Ascending),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    /// <summary>
    /// A source of one column of each kind, generated from <paramref name="seed"/> so that a source built
    /// from the same seed holds the same values on every machine and in every run.
    /// </summary>
    private static WrittenRows Built(int rowCount, int seed)
    {
        var goods = new string[rowCount];
        var wholes = new long[rowCount];
        var points = new Fixed64[rowCount];
        var state = (ulong)seed;
        for (var row = 0; row < rowCount; row++)
        {
            state = Stepped(state);
            goods[row] = Goods[(int)((state >> 33) % (ulong)Goods.Length)];
            state = Stepped(state);
            wholes[row] = (long)((state >> 33) % DistinctValues) - ((long)DistinctValues / 2);
            state = Stepped(state);
            points[row] = Fixed64.FromRaw((long)((state >> 33) % DistinctValues) - ((long)DistinctValues / 2));
        }

        return new WrittenRows([goods, wholes, points]);
    }

    private static ulong Stepped(ulong state) => (state * 6364136223846793005UL) + 1442695040888963407UL;

    private static long[] Counting(int rowCount)
    {
        var wholes = new long[rowCount];
        for (var row = 0; row < rowCount; row++)
        {
            wholes[row] = row;
        }

        return wholes;
    }

    private static void MadeSmallest(long[] wholes)
    {
        for (var row = wholes.Length - VisibleRows; row < wholes.Length; row++)
        {
            wholes[row] = row - wholes.Length;
        }
    }

    /// <summary>
    /// Writes one generation of heavily tied values over the same arrays. The row is mixed into the generator
    /// before the remainder is taken, so two generations put different rows in the same tie group; a key
    /// linear in the row (the row times a prime, modulo a few values) would give both generations the same
    /// groups, where sorting by the row and sorting by the previous order agree and the tie-break is free.
    /// </summary>
    private static void MadeGeneration(int generation, string[] goods, long[] wholes)
    {
        var state = (ulong)generation;
        for (var row = 0; row < wholes.Length; row++)
        {
            state = Stepped(state + (ulong)row);
            goods[row] = Goods[(int)((state >> 33) % (ulong)Goods.Length)];
            state = Stepped(state);
            wholes[row] = (long)((state >> 33) % DistinctValues) - ((long)DistinctValues / 2);
        }
    }

    private static TableWidget Table(RowSource rows, int[] columnWidths) =>
        new(rows, columnWidths, RowHeight, new FixedAdvanceFontFace(), PixelSize);

    private static WidgetTree TreeOf(TableWidget table)
    {
        var tree = new WidgetTree();
        tree.AddTable(WidgetTree.Root, table);
        return tree;
    }

    /// <summary>
    /// The order <c>OrderBy</c> gives over the same rows, with the tie-break written out rather than left to
    /// its stability, because the tie-break is itself what is under test.
    /// </summary>
    private static int[] ReferenceOrder(RowSource rows, int column, SortDirection direction)
    {
        var sourceOrder = Enumerable.Range(0, rows.RowCount);
        return rows.KindOf(column) switch
        {
            ColumnKind.Text => InOrder(
                sourceOrder, row => rows.Text(row, column).ToString(), direction, StringComparer.Ordinal),
            ColumnKind.Whole => InOrder(
                sourceOrder, row => rows.Whole(row, column), direction, Comparer<long>.Default),
            _ => InOrder(
                sourceOrder, row => rows.FixedPoint(row, column).Raw, direction, Comparer<long>.Default),
        };
    }

    private static int[] InOrder<TKey>(
        IEnumerable<int> rows, Func<int, TKey> keyOf, SortDirection direction, IComparer<TKey> comparer) =>
        (direction == SortDirection.Ascending
                ? rows.OrderBy(keyOf, comparer)
                : rows.OrderByDescending(keyOf, comparer))
            .ThenBy(row => row)
            .ToArray();

    private static long[] ValuesInSourceOrder(RowSource rows) =>
        Enumerable.Range(0, rows.RowCount).Select(row => rows.Whole(row, WholeColumn)).ToArray();

    private static int[] RowsShown(TableWidget table, int columns)
    {
        var shown = new int[table.RowsLaidOut];
        for (var position = 0; position < shown.Length; position++)
        {
            shown[position] = table.Cells[position * columns].Row;
        }

        return shown;
    }

    private static string[] TextShown(TableWidget table, int columns, int column)
    {
        var shown = new string[table.RowsLaidOut];
        for (var position = 0; position < shown.Length; position++)
        {
            shown[position] = table.TextOf(table.Cells[(position * columns) + column]).ToString();
        }

        return shown;
    }

    private static string[] WholeTextOf(RowSource rows, int[] order) =>
        order.Select(row => rows.Whole(row, WholeColumn).ToString(CultureInfo.InvariantCulture)).ToArray();

    /// <summary>
    /// A source a test grows, of one whole-number column holding the row number itself, so a sort over it has
    /// an order a test can write out whatever the count is.
    /// </summary>
    private sealed class CountedRows(int rowCount) : RowSource
    {
        /// <summary>How many rows the source holds now; a test changes it between layouts.</summary>
        public int HeldRows { get; set; } = rowCount;

        public override int RowCount => HeldRows;

        public override int ColumnCount => 1;

        protected override ColumnKind KindOfColumn(int column) => ColumnKind.Whole;

        protected override ReadOnlySpan<char> TextOf(int row, int column) => default;

        protected override long WholeOf(int row, int column) => row;

        protected override Fixed64 FixedPointOf(int row, int column) => default;
    }
}
