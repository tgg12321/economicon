// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Economicon.DevTools;

/// <summary>
/// What the tools' inspector shows of a running world: what it holds, a page of one store's rows, one
/// entity in every component it is in, one def's fields with the pack each value came from, the metric
/// series it holds, and the inspector views its modules registered with the rows of the one chosen. Every one of
/// them is a state query answered at a tick boundary (<see cref="StateQueries"/>), read out of the answer's
/// own JSON, so the inspector shows exactly what <c>econ inspect</c> and the control API answer and the two
/// can never disagree (.claude/rules/visibility.md).
/// </summary>
/// <remarks>
/// A listing is built when an answer arrives, which is when a developer clicked, and never on a frame of its
/// own: the tools' frame writes what it already holds into its widgets and allocates nothing
/// (<see cref="ToolsScreen.Refresh"/>). Which listing an answer lands in is the answer's own
/// <c>shape</c>, so a query asked by its text alone - a store, an entity or a def - lands where a reader of
/// that kind looks, and nothing here parses the query to decide.
/// </remarks>
internal sealed class Inspector
{
    /// <summary>What the inspector says before anything has been asked of the run.</summary>
    internal const string NothingAskedYet = "Nothing asked yet.";

    // The listings as they start: a pack may lay them out wherever it likes, and an empty one says why it is
    // empty rather than standing blank.
    private const string NothingShown = "Nothing shown yet.";

    private readonly StateQueries _queries;
    private readonly StringBuilder _lines = new();

    // What the inspector itself last asked for and where that page started. Its own and not the channel's:
    // the plots ask the same channel between two of a developer's clicks (MetricPlots), so what the channel
    // last carried is no answer to "which page is the inspector showing".
    private string _asked = string.Empty;
    private int _from;

    // What a click wants asked, held until the channel is free. One query is outstanding at a time, so a
    // click that landed while a plot was being answered would be refused rather than answered; the inspector
    // goes first on the next frame instead (ToolsView.ReadWhatTheStateChannelAnswered).
    private string? _wanted;
    private int _wantedFrom;

    internal Inspector(StateQueries queries) => _queries = queries;

    /// <summary>Which tick boundary the answers on show came from, or that the run has not answered yet.</summary>
    internal string Showing { get; private set; } = NothingAskedYet;

    /// <summary>
    /// Which part of the answer is shown: what it is of, where the page starts, how much there is in all and
    /// where the next page starts. Also where a refusal is said, because a refusal is the answer to the
    /// asking.
    /// </summary>
    internal string Page { get; private set; } = NothingAskedYet;

    /// <summary>Every store and def the world holds, by the <c>pack:name</c> each dense ID stands for.</summary>
    internal string Stores { get; private set; } = NothingShown;

    /// <summary>A page of the chosen store's rows, each behind its own row number.</summary>
    internal string Rows { get; private set; } = NothingShown;

    /// <summary>One entity in every component it is in, each with that component's values.</summary>
    internal string Entity { get; private set; } = NothingShown;

    /// <summary>One def's fields, each with its value and the pack that value was written in.</summary>
    internal string Def { get; private set; } = NothingShown;

    /// <summary>Every metric series the world holds, by the name its instrument was created under.</summary>
    internal string Metrics { get; private set; } = NothingShown;

    /// <summary>Every inspector view the world's modules registered, each with its title.</summary>
    internal string Views { get; private set; } = NothingShown;

    /// <summary>A page of the chosen view's rows, as the module that registered it wrote them.</summary>
    internal string ViewRows { get; private set; } = NothingShown;

    /// <summary>Where the next page of the answer on show starts, or null where it reached the end.</summary>
    internal int? Next { get; private set; }

    /// <summary>
    /// Whether what the inspector shows has moved since the tools last wrote it into their widgets: an
    /// answer arrived, or an asking was refused before the run was ever told of it.
    /// </summary>
    internal bool Moved { get; private set; }

    /// <summary>Takes what moved, so the next frame writes nothing until something moves again.</summary>
    internal void TakeWhatMoved() => Moved = false;

    /// <summary>
    /// Asks the run for <paramref name="query"/> from its first page. An empty query asks nothing; a query
    /// the run refuses leaves the reason in <see cref="Page"/>.
    /// </summary>
    internal void Ask(ReadOnlySpan<char> query)
    {
        if (!query.IsEmpty)
        {
            Wants(new string(query), from: 0);
        }
    }

    /// <summary>
    /// Asks for the next page of whatever is on show. A page that reached the end of what it is of is asked
    /// again rather than walked past, so clicking on at the end shows the same last page.
    /// </summary>
    internal void PageForward() => Wants(_asked, Next ?? _from);

    /// <summary>Asks for the page before the one on show, stopping at the first.</summary>
    internal void PageBack() => Wants(_asked, int.Max(_from - StateQueries.RowsAPage, 0));

    /// <summary>Whether a click is waiting for the channel to be free before it is asked.</summary>
    internal bool WantsAnAnswer => _wanted is not null;

    /// <summary>
    /// Asks the run for what the last click wanted. Called by whoever owns the channel, on a frame where
    /// nothing is outstanding, so the inspector never loses a click to a plot being answered.
    /// </summary>
    internal void AskWhatWasClicked()
    {
        var wanted = _wanted!;
        _wanted = null;
        AskedFor(wanted, _wantedFrom);
    }

    /// <summary>
    /// Takes whatever the run has answered, writes it into the listing its shape belongs in, and answers
    /// whether anything the inspector shows moved. A frame with nothing outstanding reads nothing.
    /// </summary>
    internal bool ReadWhatTheRunAnswered()
    {
        if (!_queries.Waiting)
        {
            return false;
        }

        if (!_queries.ReadWhatTheRunAnswered())
        {
            if (_queries.Refusal is not { } refused)
            {
                return false;
            }

            Page = refused;
            Moved = true;
            return true;
        }

        using var answer = JsonDocument.Parse(_queries.Answer);
        Read(answer.RootElement);
        Moved = true;
        return true;
    }

    private void Wants(string query, int from)
    {
        _wanted = query;
        _wantedFrom = from;
    }

    private void AskedFor(string query, int from)
    {
        if (query.Length == 0)
        {
            Page = NothingAskedYet;
            Moved = true;
            return;
        }

        if (!_queries.Ask(query, from) && _queries.Refusal is { } refused)
        {
            Page = refused;
            Moved = true;
            return;
        }

        _asked = query;
        _from = from;
    }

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
