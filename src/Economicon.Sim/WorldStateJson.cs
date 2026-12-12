// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One <see cref="StateQuery"/> answered on a running world as JSON: a page of a table store's rows, one row
/// of it, or one field of one row. A query is read between two ticks, when anything may read a store, so this
/// is the one answer a host, the engine's CLI and a watch all print.
/// </summary>
/// <remarks>
/// A listing is bounded, never a whole store. It carries the store's total, the row the page started at, and
/// the row the next page starts at - <c>next</c>, which is null when the page reached the end of the store.
/// Rows are numbered from 0 upward and come back in that order, so a reader that starts at
/// <see cref="StateLimits.FirstPage"/> and asks again at each answer's <c>next</c> sees every row of the
/// store exactly once.
/// </remarks>
public static class WorldStateJson
{
    /// <summary>Writes the answer to <paramref name="query"/> as JSON.</summary>
    /// <param name="world">The world to read, between two of its ticks.</param>
    /// <param name="query">What to read. A page of rows, one row, or one field of a row.</param>
    /// <param name="page">Where a listing starts and how many rows it may hold.</param>
    /// <param name="output">Where the JSON is written.</param>
    /// <exception cref="ArgumentException">
    /// The world has no such store, the store is no table of rows, or the query is about an entity or a metric
    /// series, which this does not answer.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The store has no such row, column, or row to start a page at.
    /// </exception>
    public static void Write(World world, StateQuery query, StatePage page, Stream output)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(output);

        // Nothing is written until everything the answer needs is known, so a refusal leaves no half answer
        // behind (FieldImageJson writes the same way).
        var table = TheTableOf(world, query);
        var kinds = TheKindsOf(table);
        var pageEnd = 0;
        if (query.Shape == StateQueryShape.Store)
        {
            pageEnd = ThePageEndIn(table, page);
        }
        else
        {
            MustHoldWhatIsNamedIn(table, query);
        }

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteString("query", query.ToString());
        writer.WriteString("shape", TextOf(query.Shape));
        writer.WriteString("store", table.Id.ToString());
        if (query.Shape == StateQueryShape.Field)
        {
            WriteTheField(writer, table, kinds, query);
        }
        else if (query.Shape == StateQueryShape.Row)
        {
            WriteTheRow(writer, table, kinds, query.Row);
        }
        else
        {
            WriteThePage(writer, table, kinds, page, pageEnd);
        }

        writer.WriteEndObject();
    }

    private static void WriteTheField(
        Utf8JsonWriter writer, TableStore table, StoredValueKind[] kinds, StateQuery query)
    {
        writer.WriteNumber("row", query.Row);
        writer.WriteNumber("field", query.Field);
        writer.WriteString("type", StoredValue.TextOf(kinds[query.Field]));
        ValueAt(table, kinds[query.Field], query.Field, query.Row).WriteTo(writer, "value");
    }

    private static void WriteTheRow(Utf8JsonWriter writer, TableStore table, StoredValueKind[] kinds, int row)
    {
        WriteTheColumns(writer, kinds);
        writer.WriteNumber("row", row);
        writer.WriteStartArray("values");
        WriteTheValuesIn(writer, table, kinds, row);
        writer.WriteEndArray();
    }

    private static void WriteThePage(
        Utf8JsonWriter writer, TableStore table, StoredValueKind[] kinds, StatePage page, int pageEnd)
    {
        WriteTheColumns(writer, kinds);
        writer.WriteNumber("total", table.RowCount);
        writer.WriteNumber("from", page.From);
        writer.WriteStartArray("rows");
        for (var row = page.From; row < pageEnd; row++)
        {
            writer.WriteStartArray();
            WriteTheValuesIn(writer, table, kinds, row);
            writer.WriteEndArray();
        }

        writer.WriteEndArray();
        if (pageEnd < table.RowCount)
        {
            writer.WriteNumber("next", pageEnd);
            return;
        }

        writer.WriteNull("next");
    }

    private static void WriteTheColumns(Utf8JsonWriter writer, StoredValueKind[] kinds)
    {
        writer.WriteStartArray("columns");
        foreach (var kind in kinds)
        {
            writer.WriteStringValue(StoredValue.TextOf(kind));
        }

        writer.WriteEndArray();
    }

    private static void WriteTheValuesIn(
        Utf8JsonWriter writer, TableStore table, StoredValueKind[] kinds, int row)
    {
        for (var column = 0; column < kinds.Length; column++)
        {
            ValueAt(table, kinds[column], column, row).WriteTo(writer);
        }
    }

    private static TableStore TheTableOf(World world, StateQuery query)
    {
        if (query.Shape is StateQueryShape.Entity or StateQueryShape.Series || query.NamesAnEntity)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"Query '{query}' names an entity or a metric series, not a table store's rows."),
                nameof(query));
        }

        return world.GetStore(query.Id) is TableStore table
            ? table
            : throw new ArgumentException(
                FormattableString.Invariant(
                    $"Query '{query}' is about store '{query.Id}', which is no table of rows and columns."),
                nameof(query));
    }

    private static StoredValueKind[] TheKindsOf(TableStore table)
    {
        var kinds = new StoredValueKind[table.ColumnCount];
        for (var column = 0; column < kinds.Length; column++)
        {
            kinds[column] = KindOf(table.ColumnTypeAt(column));
        }

        return kinds;
    }

    // A column of a table store holds one of exactly three types and the store refuses any other
    // (TableStore's constructor), so the last is the one the other two are not.
    private static StoredValueKind KindOf(Type held) => held == typeof(long)
        ? StoredValueKind.WholeNumber
        : held == typeof(Fixed64) ? StoredValueKind.ExactFraction : StoredValueKind.ContentReference;

    private static StoredValue ValueAt(TableStore table, StoredValueKind kind, int column, int row) => kind switch
    {
        StoredValueKind.WholeNumber => StoredValue.OfAWholeNumber(table.Read<long>(column)[row]),
        StoredValueKind.ExactFraction => StoredValue.OfAnExactFraction(table.Read<Fixed64>(column)[row]),
        _ => StoredValue.OfAContentReference(table.Read<ContentRef>(column)[row].DenseId),
    };

    // One row past the last the page holds. A page may start at the first row of an empty store, which
    // answers no rows; any other start past the end is a page token this store cannot take.
    private static int ThePageEndIn(TableStore table, StatePage page)
    {
        if (page.From > 0 && page.From >= table.RowCount)
        {
            var reason = FormattableString.Invariant(
                $"Table store '{table.Id}' has no row {page.From} to start a page at: it has {table.RowCount}.");

            throw new ArgumentOutOfRangeException(nameof(page), reason);
        }

        var end = page.From + page.Size;

        return end < table.RowCount ? end : table.RowCount;
    }

    // The row a single-row or single-field query names, and the column a field query names, checked before a
    // byte of the answer is written.
    private static void MustHoldWhatIsNamedIn(TableStore table, StateQuery query)
    {
        if (query.Row >= table.RowCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(query),
                FormattableString.Invariant(
                    $"Table store '{table.Id}' has no row {query.Row}: it has {table.RowCount} rows."));
        }

        if (query.Shape == StateQueryShape.Field)
        {
            _ = table.ColumnTypeAt(query.Field);
        }
    }

    // Entity and Series are refused before this, so what is left is the three shapes of a table store.
    private static string TextOf(StateQueryShape shape) => shape switch
    {
        StateQueryShape.Store => "store",
        StateQueryShape.Row => "row",
        _ => "field",
    };
}
