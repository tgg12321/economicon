// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Sim;

public static partial class WorldStateJson
{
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
}
