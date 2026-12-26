// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

public static partial class WorldStateJson
{
    // A def and the ID table are of the content the world is running on, not of one of its stores: the
    // database a world holds answers both, so a reload that swapped that database is read back here, and a
    // snapshot restored into a world built from the same packs answers them the same way a running world does.
    private static void WriteTheFieldsOfTheDef(World world, StateQuery query, StatePage page, Stream output)
    {
        var slot = TheDefSlotOf(world, query, page.Size);
        var fields = world.Defs.FieldsOf(slot);
        var pageEnd = ThePageEndAmong(
            fields.Length, page, FormattableString.Invariant($"Def '{query.Id}'"), "field");

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        WriteTheQuery(writer, query);
        writer.WriteString("def", query.Id.ToString());

        // The dense ID the run gave the def, which is what state and a reference in another def hold: an
        // agent reading a store's ContentRef column finds the def it stands for by this number.
        writer.WriteNumber("slot", slot);
        writer.WriteNumber("total", fields.Length);
        writer.WriteNumber("from", page.From);
        writer.WriteStartArray("fields");
        for (var at = page.From; at < pageEnd; at++)
        {
            writer.WriteStartObject();
            writer.WriteString("path", fields[at].Path);
            writer.WriteString("kind", fields[at].Kind);
            writer.WriteString("value", fields[at].Value);

            // Which pack set this value, so a reader sees at once where a mod changed the content the world
            // is running on (work/m5-inspector-profiler/questions.md, A3).
            writer.WriteString("pack", world.Defs.PackOfField(slot, fields[at].Path));
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        WriteTheNext(writer, pageEnd, fields.Length);
        writer.WriteEndObject();
    }

    // The stores first and the defs after them, each dense ID counted inside its own section, so one page
    // walk reads the whole table and nothing is numbered twice.
    private static void WriteTheIdTable(World world, StateQuery query, StatePage page, Stream output)
    {
        var total = world.StoreCount + world.Defs.Count;
        var pageEnd = ThePageEndAmong(total, page, "The ID table", "entry");

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        WriteTheQuery(writer, query);
        writer.WriteNumber("total", total);
        writer.WriteNumber("from", page.From);
        writer.WriteStartArray("ids");
        for (var at = page.From; at < pageEnd; at++)
        {
            var ofAStore = at < world.StoreCount;
            writer.WriteStartObject();
            writer.WriteString("section", (ofAStore ? IdTable.StoreSection : IdTable.ContentSection).ToString());
            writer.WriteNumber("dense", ofAStore ? at : at - world.StoreCount);
            writer.WriteString(
                "name",
                ofAStore
                    ? world.GetStore(at).Id.ToString()
                    : world.Defs.IdAt(at - world.StoreCount).ToString());

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        WriteTheNext(writer, pageEnd, total);
        writer.WriteEndObject();
    }

    private static int TheDefSlotOf(World world, StateQuery query, int pageSize)
    {
        if (world.Defs.TryGetSlot(query.Id, out var slot))
        {
            return slot;
        }

        if (world.Defs.Count == 0)
        {
            throw Refused(query, "this world is running on no content, so it holds no defs");
        }

        var held = WorldState.NamesOnAPage(world.Defs.Count, pageSize, at => world.Defs.IdAt(at).ToString());

        throw Refused(
            query,
            FormattableString.Invariant(
                $"the content this world is running on holds no def '{query.Id}'. It holds: {held}"));
    }
}
