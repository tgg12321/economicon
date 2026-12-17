// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.IO.Hashing;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Whether hashing a decimal column is the same work as hashing a whole-number column of the same width:
/// the same bytes, in the same place, through the same call. It is what says whether a decimal column needs
/// a bench scenario of its own or whether <c>hash-load</c>'s per-byte time already covers it
/// (work/m2-tier-a-stores/goal.md, "Cost and mods").
/// </summary>
public class DecimalColumnHashPathTests
{
    // hash-load's shape, at a size a fast test can carry: the per-byte work is the same at any row count.
    private const int Rows = 1_000;
    private const int Columns = 4;

    // Where the header keeps one type code per column: the version (4 bytes), the column count (4) and the
    // row count (8) come first (TableStore's remarks on its byte form).
    private const int TypeCodesOffset = 16;

    private static readonly NamespacedId Decimals = new("test:decimal-columns");
    private static readonly NamespacedId WholeNumbers = new("test:whole-number-columns");

    /// <summary>
    /// Catches a hash that reads a decimal column differently from a whole-number one: a per-value loop, a
    /// copy into a buffer, a normalisation pass. Each table's hash is the package's hash of its own byte
    /// form, and the two forms are the same length and differ only where the header names the column types,
    /// so the bytes hashed and the call that hashes them are the same for both.
    /// </summary>
    [Test]
    public void Hash_OfADecimalColumnAndOfAWholeNumberColumnOfTheSameWidth_IsTheSameBytesThroughTheSameCall()
    {
        var decimals = FilledDecimals();
        var wholeNumbers = FilledWholeNumbers();

        var decimalBytes = BytesOf(decimals);
        var wholeNumberBytes = BytesOf(wholeNumbers);

        Assert.Multiple(() =>
        {
            Assert.That(decimalBytes, Has.Length.EqualTo(wholeNumberBytes.Length), "the bytes hashed");
            Assert.That(
                IndicesWhereTheyDiffer(decimalBytes, wholeNumberBytes),
                Is.EqualTo(Enumerable.Range(TypeCodesOffset, Columns)),
                "the bytes that differ: the header's column type codes and nothing else");
            Assert.That(decimals.Hash(), Is.EqualTo(XxHash3.HashToUInt64(decimalBytes)), "the decimal table's hash");
            Assert.That(
                wholeNumbers.Hash(),
                Is.EqualTo(XxHash3.HashToUInt64(wholeNumberBytes)),
                "the whole-number table's hash");
        });
    }

    private static TableStore FilledDecimals()
    {
        var table = new TableStore(Decimals, Rows, typeof(double), typeof(double), typeof(double), typeof(double));
        for (var column = 0; column < Columns; column++)
        {
            var values = table.Write<double>(column);
            for (var row = 0; row < values.Length; row++)
            {
                // The bits of the whole number the other table holds in the same cell, so the two byte forms
                // can differ nowhere but in the header.
                values[row] = BitConverter.Int64BitsToDouble(CellAt(column, row));
            }
        }

        return table;
    }

    private static TableStore FilledWholeNumbers()
    {
        var table = new TableStore(WholeNumbers, Rows, typeof(long), typeof(long), typeof(long), typeof(long));
        for (var column = 0; column < Columns; column++)
        {
            var values = table.Write<long>(column);
            for (var row = 0; row < values.Length; row++)
            {
                values[row] = CellAt(column, row);
            }
        }

        return table;
    }

    // A number of its own for every cell, so a column or a row the hash skipped would show.
    private static long CellAt(int column, int row) => ((long)column * Rows) + row;

    private static IEnumerable<int> IndicesWhereTheyDiffer(byte[] left, byte[] right) =>
        Enumerable.Range(0, Math.Min(left.Length, right.Length)).Where(index => left[index] != right[index]);

    private static byte[] BytesOf(TableStore store)
    {
        var writer = new ArrayBufferWriter<byte>();
        store.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }
}
