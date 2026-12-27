// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.UI;

/// <summary>
/// Writes one copy of a screen as JSON, so an agent can read a screen without a window. One object holding
/// the frame the copy was taken at, the page it is (the same <c>total</c>, <c>from</c> and <c>next</c> every
/// other bounded answer of this engine carries), and one object per widget:
/// <list type="bullet">
/// <item><description>
/// <c>widget</c>: which widget of the screen it is, counted from the root, which is what <c>parent</c> and
/// <c>firstChild</c> are in terms of.
/// </description></item>
/// <item><description><c>id</c>: the ID the widget is driven by. <c>kind</c>: the registered ID of its kind.</description></item>
/// <item><description><c>text</c>: what it says, empty for a container.</description></item>
/// <item><description>
/// <c>parent</c>, <c>firstChild</c>, <c>childCount</c>: where it sits. A widget's children are the run of
/// widgets from <c>firstChild</c>, <c>childCount</c> long, which may reach past this page; <c>parent</c> and
/// <c>firstChild</c> are -1 where there is none. The children are a run and not a list so that one widget's
/// entry stays one size however many children it holds.
/// </description></item>
/// <item><description>
/// <c>bounds</c>, <c>pixelBounds</c>: where it was laid out, in logical units and in the pixels of the
/// target it was last laid out for.
/// </description></item>
/// <item><description>
/// <c>shown</c>, <c>disabled</c>, <c>focused</c>: whether the screen shows it, whether it is turned off, and
/// whether the keyboard belongs to it.
/// </description></item>
/// <item><description>
/// <c>rows</c>: the rows a widget whose content is rows carries, as one page of them: the same
/// <c>total</c>, <c>from</c>, <c>limit</c> and <c>next</c> the screen itself is paged by, over the order the
/// widget shows its rows in, and a <c>rows</c> array of <c>{ "row": &lt;the source's own row number&gt;,
/// "cells": [&lt;one value per column&gt;], "cellsFit": [&lt;whether each column holds its whole value&gt;] }</c>.
/// <c>cellsFit</c> is null for a page of rows read past the ones on show, which nothing laid out and so
/// nothing measured. <c>rows</c> itself is null for every widget whose content is not rows, so a reader
/// finds the field on each one and needs no test for the kind.
/// </description></item>
/// <item><description>
/// <c>state</c>: what the widget's own kind reports about it, each field under a name of that kind's own - a
/// button whether it is pressed, a field its caret, a table the row it picked, a widget what it is bound to.
/// A container and any other kind that reports nothing carries an empty object, so a reader finds
/// <c>state</c> on every widget and needs no test for it.
/// </description></item>
/// </list>
/// Nothing here is read from the tree: a copy answers from itself, so the frame may rebuild the screen while
/// this runs.
/// </summary>
public static class ScreenCopyJson
{
    /// <summary>Writes <paramref name="copy"/> as one JSON object.</summary>
    /// <param name="copy">The screen to write, from <see cref="ScreenCopy.Take"/>.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="copy"/> or <paramref name="output"/> is null.</exception>
    public static void Write(ScreenCopy copy, Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        WriteTo(writer, copy);
    }

    /// <summary>The same object inside a report that holds more than the screen.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> or <paramref name="copy"/> is null.</exception>
    public static void WriteTo(Utf8JsonWriter writer, ScreenCopy copy)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(copy);

        writer.WriteStartObject();
        writer.WriteNumber("frame", copy.Frame);
        writer.WriteNumber("total", copy.Total);
        writer.WriteNumber("from", copy.From);
        writer.WriteNumber("limit", copy.Limit);
        writer.WriteStartArray("widgets");
        for (var at = 0; at < copy.Count; at++)
        {
            WriteOne(writer, copy, at);
        }

        writer.WriteEndArray();
        if (copy.Next is { } next)
        {
            writer.WriteNumber("next", next);
        }
        else
        {
            writer.WriteNull("next");
        }

        writer.WriteEndObject();
    }

    private static void WriteOne(Utf8JsonWriter writer, ScreenCopy copy, int at)
    {
        writer.WriteStartObject();
        writer.WriteNumber("widget", copy.From + at);
        writer.WriteString("id", copy.IdOf(at));
        writer.WriteString("kind", copy.KindOf(at));
        writer.WriteString("text", copy.TextOf(at));
        writer.WriteNumber("parent", copy.ParentOf(at));
        writer.WriteNumber("firstChild", copy.FirstChildOf(at));
        writer.WriteNumber("childCount", copy.ChildCountOf(at));
        WriteBox(writer, "bounds", copy.RectangleOf(at));
        WriteBox(writer, "pixelBounds", copy.PixelRectangleOf(at));
        writer.WriteBoolean("shown", copy.IsShown(at));
        writer.WriteBoolean("disabled", copy.IsDisabled(at));
        writer.WriteBoolean("focused", copy.IsFocused(at));
        WriteRows(writer, copy, at);
        WriteState(writer, copy, at);
        writer.WriteEndObject();
    }

    private static void WriteRows(Utf8JsonWriter writer, ScreenCopy copy, int at)
    {
        if (!copy.HasRows(at))
        {
            writer.WriteNull("rows");
            return;
        }

        writer.WriteStartObject("rows");
        writer.WriteNumber("total", copy.RowTotalOf(at));
        writer.WriteNumber("from", copy.FirstRowOf(at));
        writer.WriteNumber("limit", copy.RowLimit);
        writer.WriteStartArray("rows");
        for (var row = 0; row < copy.RowsHeldOf(at); row++)
        {
            writer.WriteStartObject();
            writer.WriteNumber("row", copy.RowNumberOf(at, row));
            writer.WriteStartArray("cells");
            for (var column = 0; column < copy.ColumnCountOf(at); column++)
            {
                writer.WriteStringValue(copy.CellOf(at, row, column));
            }

            writer.WriteEndArray();
            WriteWhichCellsFit(writer, copy, at, row);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        if (copy.NextRowOf(at) is { } next)
        {
            writer.WriteNumber("next", next);
        }
        else
        {
            writer.WriteNull("next");
        }

        writer.WriteEndObject();
    }

    // One truth per cell of the row, saying whether the column holds its whole value: null for a page of rows
    // read past the ones on show, which nothing laid out and so nothing measured.
    private static void WriteWhichCellsFit(Utf8JsonWriter writer, ScreenCopy copy, int at, int row)
    {
        if (!copy.RowsAreTheOnesDrawn(at))
        {
            writer.WriteNull("cellsFit");
            return;
        }

        writer.WriteStartArray("cellsFit");
        for (var column = 0; column < copy.ColumnCountOf(at); column++)
        {
            writer.WriteBooleanValue(copy.CellHoldsItsWholeText(at, row, column));
        }

        writer.WriteEndArray();
    }

    private static void WriteState(Utf8JsonWriter writer, ScreenCopy copy, int at)
    {
        writer.WriteStartObject("state");
        for (var field = 0; field < copy.FieldCountOf(at); field++)
        {
            var reported = copy.FieldOf(at, field);
            writer.WritePropertyName(reported.Name);
            switch (reported.Kind)
            {
                case ReportedFieldKind.Text:
                    writer.WriteStringValue(reported.Text);
                    break;
                case ReportedFieldKind.Truth:
                    writer.WriteBooleanValue(reported.Truth);
                    break;
                default:
                    writer.WriteNumberValue(reported.Whole);
                    break;
            }
        }

        writer.WriteEndObject();
    }

    private static void WriteBox(Utf8JsonWriter writer, string name, LaidOutRect box)
    {
        writer.WriteStartObject(name);
        writer.WriteNumber("x", box.X);
        writer.WriteNumber("y", box.Y);
        writer.WriteNumber("width", box.Width);
        writer.WriteNumber("height", box.Height);
        writer.WriteEndObject();
    }
}
