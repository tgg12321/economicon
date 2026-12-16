// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// A page of differences between two world states as JSON: the total, where the page starts, the differences
/// themselves and where the next page starts. The same shape a state query's page has
/// (<see cref="Economicon.Sim.WorldStateJson"/>), so the text form of a diff is whatever
/// <see cref="AnswerText"/> makes of this and the two can never disagree.
/// </summary>
internal static class DiffReportJson
{
    public static void Write(StateDifferences differences, Stream output)
    {
        using var writer = new Utf8JsonWriter(output);
        WriteTo(writer, differences);
    }

    /// <summary>The same page as one object of a report that holds more than the differences.</summary>
    public static void WriteTo(Utf8JsonWriter writer, StateDifferences differences)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(differences);
        writer.WriteStartObject();
        writer.WriteNumber("total", differences.Total);
        writer.WriteNumber("from", differences.From);
        writer.WriteStartArray("differences");
        for (var at = 0; at < differences.Count; at++)
        {
            WriteOne(writer, differences[at]);
        }

        writer.WriteEndArray();
        if (differences.Next is { } next)
        {
            writer.WriteNumber("next", next);
        }
        else
        {
            writer.WriteNull("next");
        }

        writer.WriteEndObject();
    }

    private static void WriteOne(Utf8JsonWriter writer, StateDifference difference)
    {
        writer.WriteStartObject();
        writer.WriteString("store", difference.Store.ToString());
        if (difference.Entity is { } entity)
        {
            writer.WriteString("entity", entity.ToString());
        }
        else if (difference.Row >= 0)
        {
            writer.WriteNumber("row", difference.Row);
        }

        if (difference.Field >= 0)
        {
            writer.WriteNumber("field", difference.Field);
        }

        // Either both states hold a value here and the report gives both, or one of them does not and the
        // report says which, the same two ways one difference reads out as a line.
        if (difference.First is { } first && difference.Second is { } second)
        {
            first.WriteTo(writer, "first");
            second.WriteTo(writer, "second");
        }
        else
        {
            writer.WriteString("differs", StateDifference.TextOf(difference.Side));
        }

        writer.WriteEndObject();
    }
}
