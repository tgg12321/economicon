// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Sim;

public static partial class WorldStateJson
{
    // An inspector view is a module's own listing of its state, not a store: the world holds what the
    // modules registered, so one answer lists the views and another is the rows of one, written by the
    // module that registered it (work/m5-inspector-profiler/goal.md, World inspector).
    private static void WriteTheInspectorViews(World world, StateQuery query, StatePage page, Stream output)
    {
        var pageEnd = ThePageEndAmong(world.InspectorViewCount, page, "The inspector views", "view");

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        WriteTheQuery(writer, query);
        writer.WriteNumber("total", world.InspectorViewCount);
        writer.WriteNumber("from", page.From);
        writer.WriteStartArray("views");
        for (var at = page.From; at < pageEnd; at++)
        {
            var view = world.GetInspectorView(at);
            writer.WriteStartObject();
            writer.WriteString("view", view.Id.ToString());
            writer.WriteString("title", view.Title);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        WriteTheNext(writer, pageEnd, world.InspectorViewCount);
        writer.WriteEndObject();
    }

    private static void WriteTheRowsOfTheInspectorView(
        World world, StateQuery query, StatePage page, Stream output)
    {
        var order = TheInspectorViewOf(world, query, page.Size);
        var view = world.GetInspectorView(order);

        // The whole page is collected before a byte is written, as every other answer is: a view that throws
        // half way through writing its rows then leaves no half answer behind.
        var rows = new InspectorRows(page.From, page.Size);
        WhatTheViewWrote(world, query, order, rows);
        var pageEnd = ThePageEndAmong(
            rows.Count, page, FormattableString.Invariant($"Inspector view '{view.Id}'"), "row");

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        WriteTheQuery(writer, query);
        writer.WriteString("view", view.Id.ToString());
        writer.WriteString("title", view.Title);
        writer.WriteNumber("total", rows.Count);
        writer.WriteNumber("from", page.From);
        writer.WriteStartArray("rows");
        for (var held = 0; held < rows.Held; held++)
        {
            writer.WriteStartObject();
            writer.WriteString("label", rows.LabelAt(held));
            writer.WriteString("value", rows.ValueAt(held));
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        WriteTheNext(writer, pageEnd, rows.Count);
        writer.WriteEndObject();
    }

    // The boundary for a view's own code, as the load has one for a module's (WorldBuilder.Register): a mod
    // whose view throws leaves a refused answer naming the view and its module, and the run goes on
    // (.claude/rules/moddability.md). Catching every exception is what that boundary means; nothing else
    // here catches one.
    private static void WhatTheViewWrote(World world, StateQuery query, int order, InspectorRows rows)
    {
        try
        {
            world.GetInspectorView(order).Writes(rows);
        }
        catch (Exception cause)
        {
            var view = world.GetInspectorView(order).Id;
            var module = world.ModuleOfInspectorView(order);

            throw Refused(
                query,
                FormattableString.Invariant(
                    $"inspector view '{view}' of module '{module}' failed while it wrote its rows: {cause.Message}"),
                cause);
        }
    }

    private static int TheInspectorViewOf(World world, StateQuery query, int pageSize)
    {
        for (var order = 0; order < world.InspectorViewCount; order++)
        {
            if (world.GetInspectorView(order).Id == query.Id)
            {
                return order;
            }
        }

        if (world.InspectorViewCount == 0)
        {
            throw Refused(query, "no module of this world registered an inspector view");
        }

        var held = WorldState.NamesOnAPage(
            world.InspectorViewCount, pageSize, at => world.GetInspectorView(at).Id.ToString());

        throw Refused(
            query,
            FormattableString.Invariant($"this world has no inspector view '{query.Id}'. It has: {held}"));
    }
}
