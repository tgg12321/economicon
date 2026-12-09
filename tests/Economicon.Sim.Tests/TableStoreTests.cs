// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The table store: a fixed number of rows and one array per column, handed out as spans over the table's
/// own memory.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class TableStoreTests
{
    private const int Rows = 8;
    private const int LastRow = Rows - 1;

    // Enough runs that a byte allocated once a call shows.
    private const int WarmUpRuns = 2;
    private const int MeasuredRuns = 100;

    private static readonly NamespacedId Prices = new("test:prices");

    [Test]
    public void Id_OfATableReadAsAnyStore_IsTheIdItWasMadeWith()
    {
        var table = new TableStore(Prices, Rows, typeof(long));

        Assert.That(IdOfAnyStore(table), Is.EqualTo(Prices));
    }

    [TestCase(0)]
    [TestCase(Rows)]
    public void RowCount_OfATable_IsTheCountItWasMadeWith_AndTheLengthOfEveryColumn(int rows)
    {
        var table = new TableStore(Prices, rows, typeof(long), typeof(Fixed64));

        Assert.That(table.RowCount, Is.EqualTo(rows));
        Assert.That(table.Read<long>(0).Length, Is.EqualTo(rows));
        Assert.That(table.Write<Fixed64>(1).Length, Is.EqualTo(rows));
    }

    [Test]
    public void Write_AValueInALongColumn_IsReadBackFromThatColumn()
    {
        var table = new TableStore(Prices, Rows, typeof(long));

        table.Write<long>(0)[LastRow] = long.MinValue;

        Assert.That(table.Read<long>(0)[LastRow], Is.EqualTo(long.MinValue));
    }

    [Test]
    public void Write_AValueInAFixed64Column_IsReadBackFromThatColumn()
    {
        var table = new TableStore(Prices, Rows, typeof(Fixed64));

        table.Write<Fixed64>(0)[LastRow] = Fixed64.Epsilon;

        Assert.That(table.Read<Fixed64>(0)[LastRow], Is.EqualTo(Fixed64.Epsilon));
    }

    [Test]
    public void ReadAndWrite_OfOneColumn_AreTheSameMemoryEveryTime()
    {
        var table = new TableStore(Prices, Rows, typeof(long));

        var written = table.Write<long>(0);

        // Equal spans start at the same address and have the same length: no copy was handed out.
        Assert.That(table.Write<long>(0) == written, Is.True);
        Assert.That(table.Read<long>(0) == written, Is.True);
    }

    [Test]
    public void Write_ToOneColumn_LeavesTheTablesOtherColumnsAlone()
    {
        var table = new TableStore(Prices, Rows, typeof(long), typeof(long));
        table.Write<long>(0).Fill(1);

        table.Write<long>(1).Fill(2);

        Assert.That(table.Read<long>(0).Overlaps(table.Read<long>(1)), Is.False);
        Assert.That(table.Read<long>(0).ToArray(), Is.All.EqualTo(1));
        Assert.That(table.Read<long>(1).ToArray(), Is.All.EqualTo(2));
    }

    // Types the list leaves out on purpose (progress.md, T1): a float is not the same bits on every machine,
    // an int and a ulong have no type code yet, and a string is a reference.
    [TestCase(typeof(int))]
    [TestCase(typeof(ulong))]
    [TestCase(typeof(double))]
    [TestCase(typeof(string))]
    public void Constructor_AColumnOfATypeOffTheList_ThrowsNamingTheTypeAndTheStore(Type unlisted)
    {
        Assert.That(
            () => new TableStore(Prices, Rows, typeof(long), unlisted),
            Throws.ArgumentException
                .With.Message.Contains(unlisted.FullName)
                .And.Message.Contains("'test:prices'")
                .And.Message.Contains("column 1"));
    }

    [Test]
    public void Constructor_ANegativeRowCount_ThrowsNamingTheStore()
    {
        Assert.That(
            () => new TableStore(Prices, -1, typeof(long)),
            Throws.InstanceOf<ArgumentOutOfRangeException>()
                .With.Message.Contains("'test:prices'")
                .And.Message.Contains("-1"));
    }

    [TestCase(-1)]
    [TestCase(2)]
    public void Read_AColumnTheTableDoesNotHave_ThrowsNamingTheColumnAndTheStore(int column)
    {
        var table = new TableStore(Prices, Rows, typeof(long), typeof(long));

        Assert.That(
            () => ReadLongs(table, column),
            Throws.InstanceOf<ArgumentOutOfRangeException>()
                .With.Message.Contains("'test:prices'")
                .And.Message.Contains($"column {column}"));
    }

    [TestCase(-1)]
    [TestCase(2)]
    public void Write_AColumnTheTableDoesNotHave_ThrowsNamingTheColumnAndTheStore(int column)
    {
        var table = new TableStore(Prices, Rows, typeof(long), typeof(long));

        Assert.That(
            () => WriteLongs(table, column),
            Throws.InstanceOf<ArgumentOutOfRangeException>()
                .With.Message.Contains("'test:prices'")
                .And.Message.Contains($"column {column}"));
    }

    [Test]
    public void Read_AFixed64ColumnAsLongs_ThrowsNamingBothTypesAndTheStore()
    {
        var table = new TableStore(Prices, Rows, typeof(long), typeof(Fixed64));

        Assert.That(
            () => ReadLongs(table, 1),
            Throws.ArgumentException
                .With.Message.Contains("'test:prices'")
                .And.Message.Contains("column 1")
                .And.Message.Contains(typeof(Fixed64).FullName)
                .And.Message.Contains(typeof(long).FullName));
    }

    [Test]
    public void Write_ALongColumnAsFixed64_ThrowsNamingBothTypesAndTheStore()
    {
        var table = new TableStore(Prices, Rows, typeof(long), typeof(Fixed64));

        Assert.That(
            () => table.Write<Fixed64>(0).Length,
            Throws.ArgumentException
                .With.Message.Contains("'test:prices'")
                .And.Message.Contains("column 0")
                .And.Message.Contains(typeof(Fixed64).FullName)
                .And.Message.Contains(typeof(long).FullName));
    }

    // The runtime lets a long[] pass a cast to ulong[] (measured, progress.md, T2), so a cast alone would hand
    // a long column out as a type that is not on the list.
    [Test]
    public void Read_ALongColumnAsUnsignedLongs_Throws()
    {
        var table = new TableStore(Prices, Rows, typeof(long));

        Assert.That(
            () => table.Read<ulong>(0).Length,
            Throws.ArgumentException.With.Message.Contains(typeof(ulong).FullName));
    }

    [Test]
    public void ReadAndWrite_AfterWarmUp_AllocateNothing()
    {
        var table = new TableStore(Prices, Rows, typeof(long), typeof(Fixed64));
        long total = 0;

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => total += WriteThenReadEveryRow(table, run));

        Assert.That(allocated, Is.Zero);

        // The values left the measured calls: proof the reads and writes really ran and were not elided.
        // Each run adds its number in both columns of all Rows rows.
        Assert.That(total, Is.EqualTo(ExpectedTotalOfEveryRun()));
    }

    // What the trail, a snapshot or a state query sees of a store: only the store interface.
    private static NamespacedId IdOfAnyStore<TStore>(TStore store)
        where TStore : IStateStore => store.Id;

    private static int ReadLongs(TableStore table, int column) => table.Read<long>(column).Length;

    private static int WriteLongs(TableStore table, int column) => table.Write<long>(column).Length;

    private static long WriteThenReadEveryRow(TableStore table, int run)
    {
        table.Write<long>(0).Fill(run);
        table.Write<Fixed64>(1).Fill(Fixed64.FromRaw(run));

        long total = 0;
        var counts = table.Read<long>(0);
        var rates = table.Read<Fixed64>(1);
        for (var row = 0; row < counts.Length; row++)
        {
            total += counts[row] + rates[row].Raw;
        }

        return total;
    }

    // Runs are numbered 0 to WarmUpRuns + MeasuredRuns - 1; each adds 2 * Rows * its number.
    private static long ExpectedTotalOfEveryRun()
    {
        const long Runs = WarmUpRuns + MeasuredRuns;
        return 2 * Rows * (Runs * (Runs - 1) / 2);
    }
}
