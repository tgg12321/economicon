// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A tier A system reads, writes and hashes decimal columns every tick, so none of the three may allocate
/// (work/m2-tier-a-stores/goal.md, "Cost and mods"; the performance rule). Both widths are touched in every
/// measured run, so a per-value path on either would show.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class DecimalColumnAllocationTests
{
    private const int WarmUpRuns = 100;
    private const int MeasuredRuns = 10_000;

    private const int Rows = 64;
    private const int WideColumn = 0;
    private const int NarrowColumn = 1;

    private static readonly NamespacedId Field = new("test:decimal-field");

    // Where the spans read in a measured run end up, so neither the read nor the write is dead code the JIT
    // can drop in a Release build.
    private double _wideRead;
    private float _narrowRead;

    /// <summary>
    /// Catches a <c>Read</c> that copies a decimal column into a new array or boxes a value on its way out
    /// instead of handing back a span over the table's own memory.
    /// </summary>
    [Test]
    public void Read_OfADecimalColumnAfterWarmUp_AllocatesNothing()
    {
        var field = Filled();

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => ReadBothWidths(field));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_wideRead, Is.EqualTo(1.5), "the wide value the last run read");
            Assert.That(_narrowRead, Is.EqualTo(0.5f), "the narrow value the last run read");
        });
    }

    /// <summary>
    /// Catches a <c>Write</c> that allocates on the way in, and the marking of the table as written doing so.
    /// </summary>
    [Test]
    public void Write_OfADecimalColumnAfterWarmUp_AllocatesNothing()
    {
        var field = Filled();

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => WriteBothWidths(field, run));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                field.Read<double>(WideColumn)[0],
                Is.EqualTo((double)(WarmUpRuns + MeasuredRuns - 1)),
                "the value the last run wrote");
        });
    }

    /// <summary>
    /// Catches a hash of a decimal column that copies the column, normalises it or walks it value by value
    /// through an enumerator. Every measured run writes first, so no run gets the cached hash of a table
    /// nothing has written to.
    /// </summary>
    [Test]
    public void Hash_OfADecimalColumnWrittenEveryRun_AllocatesNothing()
    {
        var field = Filled();

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => HashAfterAWrite(field, run));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // Every run hashed afresh: none of them was handed the hash of an unwritten table.
            Assert.That(field.HashCount, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        });
    }

    private void ReadBothWidths(TableStore field)
    {
        _wideRead = field.Read<double>(WideColumn)[0];
        _narrowRead = field.Read<float>(NarrowColumn)[0];
    }

    private static void WriteBothWidths(TableStore field, int run)
    {
        field.Write<double>(WideColumn)[0] = run;
        field.Write<float>(NarrowColumn)[0] = run;
    }

    private static void HashAfterAWrite(TableStore field, int run)
    {
        field.Write<double>(WideColumn)[0] = run;
        field.Hash();
    }

    private static TableStore Filled()
    {
        var field = new TableStore(Field, Rows, typeof(double), typeof(float));
        field.Write<double>(WideColumn).Fill(1.5);
        field.Write<float>(NarrowColumn).Fill(0.5f);
        return field;
    }
}
