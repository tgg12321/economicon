// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Economicon.DevTools;

/// <summary>
/// How the inspector reads one answer: which listing its shape belongs in, the page line that says where it
/// starts and how far it goes, and the line each entry of it is written as. In a file of its own, as the
/// answer that writes them is (Economicon.Sim, WorldStateJson) and as the plots' reading is
/// (<see cref="MetricPlots"/>).
/// </summary>
internal sealed partial class Inspector
{
    // Where an answer lands is its own shape: a store's rows, an entity's components, a def's fields or the
    // table of what the world holds. A shape the inspector does not ask for of its own - a metric series,
    // which the plots read - still lands in the rows listing rather than being dropped, because whoever
    // typed it asked for it (work/m5-inspector-profiler/progress.md, T4).
    private void Read(JsonElement answer)
    {
        var shape = answer.GetProperty("shape").GetString();
        Next = answer.TryGetProperty("next", out var next) && next.ValueKind == JsonValueKind.Number
            ? next.GetInt32()
            : null;
        Showing = string.Create(
            CultureInfo.InvariantCulture, $"Showing the world at tick {_queries.AnsweredAt}");
        Page = PageLine(answer);
        switch (shape)
        {
            case "ids":
                Stores = Listed(answer, "ids", Named);
                break;
            case "entity":
                Entity = Listed(answer, "components", Component);
                break;
            case "def":
                Def = Listed(answer, "fields", Field);
                break;
            case "metrics":
                Metrics = Listed(answer, "metrics", Series);
                break;
            case "views":
                Views = Listed(answer, "views", View);
                break;
            case "view":
                ViewRows = Listed(answer, "rows", Row);
                break;
            default:
                Rows = RowsOfTheAnswer(answer);
                break;
        }
    }

    // What the page is of, where it starts and how far it goes, which is the line a reader pages by. The
    // query itself says what it is of, so the shape is not said again.
    private string PageLine(JsonElement answer)
    {
        var total = Whole(answer, "total");
        var from = Whole(answer, "from");
        var shown = Shown(answer);
        var next = Next is { } at ? at.ToString(CultureInfo.InvariantCulture) : "none";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{_asked}: {from} to {from + shown - 1} of {total}, next {next}");
    }

    // A store's page: the type of each column, then every row of the page behind its own row number. A
    // shape with no rows of its own - one row, one field, a series - is written out as it stands, because
    // its own names are what a reader of it is after.
    private string RowsOfTheAnswer(JsonElement answer)
    {
        _lines.Clear();
        if (answer.TryGetProperty("columns", out var columns))
        {
            Write(columns);
            _lines.Append('\n');
        }

        if (answer.TryGetProperty("rows", out var rows))
        {
            var from = Whole(answer, "from");
            for (var at = 0; at < rows.GetArrayLength(); at++)
            {
                _lines.Append(CultureInfo.InvariantCulture, $"{from + at} ");
                Write(rows[at]);
                _lines.Append('\n');
            }

            return TheLines();
        }

        // One row, one field or a series: every name of the answer but the ones the page line already said.
        foreach (var field in answer.EnumerateObject())
        {
            if (field.NameEquals("query") || field.NameEquals("shape") || field.NameEquals("columns")
                || field.NameEquals("total") || field.NameEquals("from") || field.NameEquals("next"))
            {
                continue;
            }

            _lines.Append(field.Name).Append(' ');
            Write(field.Value);
            _lines.Append('\n');
        }

        return TheLines();
    }

    private string Listed(JsonElement answer, string list, Action<StringBuilder, JsonElement> line)
    {
        _lines.Clear();
        if (!answer.TryGetProperty(list, out var entries))
        {
            return NothingShown;
        }

        for (var at = 0; at < entries.GetArrayLength(); at++)
        {
            line(_lines, entries[at]);
            _lines.Append('\n');
        }

        return TheLines();
    }

    // The lines written so far with no newline after the last of them: a text widget lays an empty last line
    // out and draws it as a row of its own, and the inspector shows the page's rows and nothing besides.
    private string TheLines()
    {
        if (_lines.Length > 0 && _lines[^1] == '\n')
        {
            _lines.Length--;
        }

        return _lines.ToString();
    }

    private static void Named(StringBuilder into, JsonElement entry) => into
        .Append(Text(entry, "section"))
        .Append(' ')
        .Append(Text(entry, "dense"))
        .Append(' ')
        .Append(Text(entry, "name"));

    private static void Component(StringBuilder into, JsonElement entry)
    {
        into.Append(Text(entry, "store")).Append(' ');
        Write(into, entry.GetProperty("columns"));
        into.Append(" = ");
        Write(into, entry.GetProperty("values"));
    }

    // A metric series by the name a query names it, which is the name typed to plot it.
    private static void Series(StringBuilder into, JsonElement entry) => into.Append(Text(entry, "series"));

    // An inspector view by the ID a query names it and the title a reader chooses it by.
    private static void View(StringBuilder into, JsonElement entry) => into
        .Append(Text(entry, "view"))
        .Append(' ')
        .Append(Text(entry, "title"));

    // One row of a view, as the module that registered it wrote the two parts.
    private static void Row(StringBuilder into, JsonElement entry) => into
        .Append(Text(entry, "label"))
        .Append(' ')
        .Append(Text(entry, "value"));

    // A def's field with the pack its value was written in, which is what says whether a mod set it.
    private static void Field(StringBuilder into, JsonElement entry) => into
        .Append(Text(entry, "path"))
        .Append(' ')
        .Append(Text(entry, "kind"))
        .Append(' ')
        .Append(Text(entry, "value"))
        .Append(" [")
        .Append(Text(entry, "pack"))
        .Append(']');

    private static void Write(StringBuilder into, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            into.Append(Text(value));
            return;
        }

        for (var at = 0; at < value.GetArrayLength(); at++)
        {
            if (at > 0)
            {
                into.Append(' ');
            }

            Write(into, value[at]);
        }
    }

    private static string Text(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.Null => "none",
            JsonValueKind.String => value.GetString()!,
            _ => value.ToString(),
        };

    private static string Text(JsonElement holder, string name) =>
        holder.TryGetProperty(name, out var value) ? Text(value) : string.Empty;

    private static int Whole(JsonElement answer, string name) =>
        answer.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt32()
            : 0;

    // How many entries the page holds, whichever list the shape carries them in: what the page line counts to.
    private static int Shown(JsonElement answer)
    {
        foreach (var field in answer.EnumerateObject())
        {
            if (field.Value.ValueKind == JsonValueKind.Array && !field.NameEquals("columns")
                && !field.NameEquals("values"))
            {
                return field.Value.GetArrayLength();
            }
        }

        return 1;
    }

    private void Write(JsonElement value) => Write(_lines, value);
}
