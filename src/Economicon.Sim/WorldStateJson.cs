// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One <see cref="StateQuery"/> answered on a running world as JSON: a page of a table store's rows, one row
/// of it, one field of one row, every component an entity is in, one component of one entity, or the samples
/// of one metric series. A query is read between two ticks, when anything may read a store, so this is the
/// one answer a host, the engine's CLI and a watch all print.
/// </summary>
/// <remarks>
/// A listing is bounded, never a whole store, an entity's every component or a whole series. It carries the
/// total, the place the page started at, and the place the next page starts at - <c>next</c>, which is null
/// when the page reached the end. Rows, components and samples are numbered from 0 upward and come back in
/// that order, so a reader that starts at <see cref="StateLimits.FirstPage"/> and asks again at each answer's
/// <c>next</c> sees every one of them exactly once. A series is answered from the sampler of the running
/// world, which holds its last samples and no more: sample 0 is the oldest it still has, and each sample
/// carries the tick it is of.
/// </remarks>
public static partial class WorldStateJson
{
    /// <summary>Writes the answer to <paramref name="query"/> as JSON.</summary>
    /// <param name="world">The world to read, between two of its ticks.</param>
    /// <param name="query">What to read: see <see cref="StateQuery.Forms"/>.</param>
    /// <param name="page">Where a listing starts and how many rows, components or samples it may hold.</param>
    /// <param name="output">Where the JSON is written.</param>
    /// <param name="asText">
    /// How a decimal number prints, which is the reader's own: working the digits out is arithmetic no
    /// assembly of the lockstep tier may do. Leave it out to read state that holds none; an answer that would
    /// print one is refused instead.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The world has no such store, series or live entity; the store is of the other kind to what the query
    /// names; the entity is in no such component; or the answer holds decimal numbers and
    /// <paramref name="asText"/> was left out.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The store has no such row or column, the component no such field, or the listing nothing at the place
    /// the page starts at.
    /// </exception>
    public static void Write(
        World world, StateQuery query, StatePage page, Stream output, DecimalNumberText? asText = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(output);

        if (query.Shape == StateQueryShape.Series)
        {
            WriteTheSamplesOf(world, query, page, output);

            return;
        }

        if (query.Shape == StateQueryShape.Def)
        {
            WriteTheFieldsOfTheDef(world, query, page, output);

            return;
        }

        if (query.Shape == StateQueryShape.Ids)
        {
            WriteTheIdTable(world, query, page, output);

            return;
        }

        if (query.Shape == StateQueryShape.Entity)
        {
            WriteTheComponentsOf(world, TheLiveEntityOf(world, query), query, page, output, asText);

            return;
        }

        // The same answer to "what reads this" a scenario claim and a watch get, so all three refuse a query
        // the world cannot answer in the same words.
        var store = WorldState.WhatAnswers(world, query, page.Size, out var whyNot)
            ?? throw Refused(query, whyNot!);
        if (store is Component component)
        {
            WriteTheFieldsOf(component, TheLiveEntityOf(world, query), query, output, asText);

            return;
        }

        WriteTheRowsOf((TableStore)store, query, page, output, asText);
    }

    private static void WriteTheRowsOf(
        TableStore table, StateQuery query, StatePage page, Stream output, DecimalNumberText? asText)
    {
        // Nothing is written until everything the answer needs is known, so a refusal leaves no half answer
        // behind (FieldImageJson writes the same way).
        var kinds = StoredFields.TheKindsIn(table);
        var pageEnd = 0;
        if (query.Shape == StateQueryShape.Store)
        {
            pageEnd = ThePageEndAmong(
                table.RowCount, page, FormattableString.Invariant($"Table store '{table.Id}'"), "row");
        }
        else
        {
            MustHoldWhatIsNamedIn(table, query);
        }

        MustPrintWhatItReads(query, kinds, table.Id, asText);
        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        WriteTheQuery(writer, query);
        writer.WriteString("store", table.Id.ToString());
        if (query.Shape == StateQueryShape.Field)
        {
            writer.WriteNumber("row", query.Row);
            WriteTheOneValue(writer, kinds[query.Field], query.Field, StoredFields.ValueAt(table, kinds, query.Field, query.Row, asText));
        }
        else if (query.Shape == StateQueryShape.Row)
        {
            WriteTheColumns(writer, kinds);
            writer.WriteNumber("row", query.Row);
            WriteTheValues(writer, kinds, column => StoredFields.ValueAt(table, kinds, column, query.Row, asText));
        }
        else
        {
            WriteThePage(writer, table, kinds, page, pageEnd, asText);
        }

        writer.WriteEndObject();
    }

    private static void WriteTheFieldsOf(
        Component component, EntityId entity, StateQuery query, Stream output, DecimalNumberText? asText)
    {
        if (!component.Holds(entity))
        {
            throw Refused(
                query,
                FormattableString.Invariant($"store '{component.Id}' holds nothing of entity {entity}"));
        }

        var kinds = StoredFields.TheKindsIn(component);
        if (query.Shape == StateQueryShape.Field)
        {
            _ = component.FieldTypeAt(query.Field);
        }

        MustPrintWhatItReads(query, kinds, component.Id, asText);
        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        WriteTheQuery(writer, query);
        writer.WriteString("store", component.Id.ToString());
        if (query.Shape == StateQueryShape.Field)
        {
            writer.WriteString("entity", entity.ToString());
            WriteTheOneValue(
                writer, kinds[query.Field], query.Field, StoredFields.ValueOf(component, kinds, query.Field, entity, asText));

            writer.WriteEndObject();

            return;
        }

        WriteTheColumns(writer, kinds);
        writer.WriteString("entity", entity.ToString());
        WriteTheValues(writer, kinds, field => StoredFields.ValueOf(component, kinds, field, entity, asText));
        writer.WriteEndObject();
    }

    // Every component the entity is in, in the world's own order of stores, so the same entity answers the
    // same way whatever page it is asked for.
    private static void WriteTheComponentsOf(
        World world,
        EntityId entity,
        StateQuery query,
        StatePage page,
        Stream output,
        DecimalNumberText? asText)
    {
        var total = 0;
        for (var order = 0; order < world.StoreCount; order++)
        {
            if (HoldsIt(world, order, entity))
            {
                total++;

                // Every component the entity is in, not only the page's: which page an answer asks for must
                // not decide whether a reader that can print no decimal number is refused.
                if (asText is null)
                {
                    var one = (Component)world.GetStore(order);
                    MustPrintWhatItReads(query, StoredFields.TheKindsIn(one), one.Id, asText);
                }
            }
        }

        var pageEnd = ThePageEndAmong(total, page, FormattableString.Invariant($"Entity {entity}"), "component");

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        WriteTheQuery(writer, query);
        writer.WriteString("entity", entity.ToString());
        writer.WriteNumber("total", total);
        writer.WriteNumber("from", page.From);
        writer.WriteStartArray("components");
        var held = 0;
        for (var order = 0; order < world.StoreCount && held < pageEnd; order++)
        {
            if (HoldsIt(world, order, entity) && held++ >= page.From)
            {
                WriteOneComponentOf(writer, (Component)world.GetStore(order), entity, asText);
            }
        }

        writer.WriteEndArray();
        WriteTheNext(writer, pageEnd, total);
        writer.WriteEndObject();
    }

    private static void WriteOneComponentOf(
        Utf8JsonWriter writer, Component component, EntityId entity, DecimalNumberText? asText)
    {
        var kinds = StoredFields.TheKindsIn(component);
        writer.WriteStartObject();
        writer.WriteString("store", component.Id.ToString());
        WriteTheColumns(writer, kinds);
        WriteTheValues(writer, kinds, field => StoredFields.ValueOf(component, kinds, field, entity, asText));
        writer.WriteEndObject();
    }

    private static bool HoldsIt(World world, int order, EntityId entity) =>
        world.GetStore(order) is Component component && component.Holds(entity);

    private static void WriteTheQuery(Utf8JsonWriter writer, StateQuery query)
    {
        writer.WriteString("query", query.ToString());
        writer.WriteString("shape", TextOf(query.Shape));
    }

    private static void WriteTheOneValue(Utf8JsonWriter writer, StoredValueKind kind, int field, StoredValue value)
    {
        writer.WriteNumber("field", field);
        writer.WriteString("type", StoredValue.TextOf(kind));
        value.WriteTo(writer, "value");
    }

    private static void WriteThePage(
        Utf8JsonWriter writer,
        TableStore table,
        StoredValueKind[] kinds,
        StatePage page,
        int pageEnd,
        DecimalNumberText? asText)
    {
        WriteTheColumns(writer, kinds);
        writer.WriteNumber("total", table.RowCount);
        writer.WriteNumber("from", page.From);
        writer.WriteStartArray("rows");
        for (var row = page.From; row < pageEnd; row++)
        {
            writer.WriteStartArray();
            for (var column = 0; column < kinds.Length; column++)
            {
                StoredFields.ValueAt(table, kinds, column, row, asText).WriteTo(writer);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
        WriteTheNext(writer, pageEnd, table.RowCount);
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

    private static void WriteTheValues(
        Utf8JsonWriter writer, StoredValueKind[] kinds, Func<int, StoredValue> valueOf)
    {
        writer.WriteStartArray("values");
        for (var column = 0; column < kinds.Length; column++)
        {
            valueOf(column).WriteTo(writer);
        }

        writer.WriteEndArray();
    }

    private static void WriteTheNext(Utf8JsonWriter writer, int pageEnd, int total)
    {
        if (pageEnd < total)
        {
            writer.WriteNumber("next", pageEnd);

            return;
        }

        writer.WriteNull("next");
    }

    private static EntityId TheLiveEntityOf(World world, StateQuery query)
    {
        var entity = query.Entity!.Value;

        return world.Entities.IsAlive(entity)
            ? entity
            : throw Refused(
                query,
                FormattableString.Invariant(
                    $"entity {entity} is not alive in this world, which has {world.Entities.LiveCount} alive"));
    }

    // One row, component or sample past the last the page holds. A page may start at the first of an empty
    // listing, which answers nothing; any other start past the end is a page token this listing cannot take.
    private static int ThePageEndAmong(int total, StatePage page, string holder, string one)
    {
        if (page.From > 0 && page.From >= total)
        {
            var reason = FormattableString.Invariant(
                $"{holder} has no {one} {page.From} to start a page at: it has {total}.");

            throw new ArgumentOutOfRangeException(nameof(page), reason);
        }

        var end = (long)page.From + page.Size;

        return end < total ? (int)end : total;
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

    // A field query prints the one field it names, and every other shape prints them all: a store of whole
    // numbers beside decimal ones answers for its whole numbers whoever reads it.
    private static void MustPrintWhatItReads(
        StateQuery query, StoredValueKind[] kinds, NamespacedId store, DecimalNumberText? asText)
    {
        if (asText is not null)
        {
            return;
        }

        var field = query.Shape == StateQueryShape.Field
            ? (kinds[query.Field] is StoredValueKind.Binary64 or StoredValueKind.Binary32 ? query.Field : -1)
            : StoredFields.TheFirstDecimalIn(kinds);
        if (field >= 0)
        {
            throw Refused(
                query,
                FormattableString.Invariant(
                    $"store '{store}' holds decimal numbers in field {field}, and whoever reads them says how a decimal number prints"));
        }
    }

    private static ArgumentException Refused(StateQuery query, string reason) => new(
        FormattableString.Invariant($"Query '{query}' cannot be answered: {reason}."),
        nameof(query));

    private static string TextOf(StateQueryShape shape) => shape switch
    {
        StateQueryShape.Store => "store",
        StateQueryShape.Row => "row",
        StateQueryShape.Entity => "entity",
        StateQueryShape.Series => "series",
        StateQueryShape.Def => "def",
        StateQueryShape.Ids => "ids",
        _ => "field",
    };
}
