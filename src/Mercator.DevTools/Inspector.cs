// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Mercator.Core;

namespace Mercator.DevTools;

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
internal sealed partial class Inspector
{
    /// <summary>What the inspector says before anything has been asked of the run.</summary>
    internal const string NothingAskedYet = "Nothing asked yet.";

    /// <summary>
    /// What the inspector says between a playback being replayed to another tick and the run answering the
    /// page again: every listing it held was of the world as the playback left it, so it says that rather
    /// than leaving a tick line standing over rows that are no longer of any world.
    /// </summary>
    internal const string ThePlaybackMoved = "The playback moved; asking that page of the world it now holds.";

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
    // click that landed while a plot was being answered would be refused rather than answered; it stays here
    // until a frame finds the channel free, and goes first then (ToolsView.ReadWhatTheStateChannelAnswered).
    private string? _wanted;

    // Null means forward. Until the outstanding page arrives, Next still points at that very page.
    // Resolve it when the channel comes free or two clicks can fetch the same rows twice.
    private int? _wantedFrom;

    // The query that text was read as, and why it is none, read when the click is taken rather than when the
    // channel comes free. Reading a query off its text splits the text and so allocates
    // (StateQueries.Ask(string, int)), and the frame the channel comes free on is any frame of a game, while
    // the frame a developer clicked on is one a game may spend. A plot carries the query it was added with
    // for the same reason (MetricPlots.Add).
    private StateQuery _wantedQuery;
    private string? _whyTheWantedTextIsNoQuery;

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
    /// Drops every listing on show and asks the run for the page the inspector was showing again, for a
    /// world a playback has replayed to another tick (<see cref="ReplayScrubber"/>). Every listing it held
    /// was answered of the world as the playback left it - a store's rows, an entity, a def - and a world
    /// that has been replayed elsewhere holds none of them any more, so they go rather than standing under a
    /// tick line of the world that followed. An inspector that has asked the run nothing has nothing to ask
    /// again and says what it said before.
    /// </summary>
    internal void AskTheWorldItNowHoldsAgain()
    {
        if (_asked.Length == 0)
        {
            return;
        }

        Stores = NothingShown;
        Rows = NothingShown;
        Entity = NothingShown;
        Def = NothingShown;
        Metrics = NothingShown;
        Views = NothingShown;
        ViewRows = NothingShown;
        Showing = ThePlaybackMoved;
        Next = null;
        Moved = true;

        // A click still waiting its turn over the one channel is left standing: it was made for the world
        // the playback holds now, so asking it is what a developer is waiting for, and asking the page the
        // inspector had instead would lose the click (<see cref="AskWhatWasClicked"/>).
        if (_wanted is null)
        {
            Wants(_asked, _from);
        }
    }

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
    internal void PageForward() => Wants(_asked, from: null);

    /// <summary>Asks for the page before the one on show, stopping at the first.</summary>
    internal void PageBack() => Wants(_asked, int.Max(_from - StateQueries.RowsAPage, 0));

    /// <summary>Whether a click is waiting for the channel to be free before it is asked.</summary>
    internal bool WantsAnAnswer => _wanted is not null;

    /// <summary>
    /// Asks the run for what the last click wanted, where the one channel is free to carry it. A frame whose
    /// channel still holds another tool's query leaves the click where it is and asks it on a later frame,
    /// so the inspector never loses a click to a plot being answered.
    /// </summary>
    internal void AskWhatWasClicked()
    {
        if (_queries.Waiting)
        {
            return;
        }

        var wanted = _wanted!;
        _wanted = null;
        AskedFor(wanted, _wantedFrom ?? Next ?? _from);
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

    private void Wants(string query, int? from)
    {
        _wanted = query;
        _wantedFrom = from;
        _whyTheWantedTextIsNoQuery = query.Length == 0
            ? null
            : StateQuery.ReasonItIsNotAQuery(query, out _wantedQuery);
    }

    private void AskedFor(string query, int from)
    {
        if (query.Length == 0)
        {
            Page = NothingAskedYet;
            Moved = true;
            return;
        }

        if (_whyTheWantedTextIsNoQuery is { } wrong)
        {
            Page = wrong;
            Moved = true;
            return;
        }

        if (!_queries.Ask(_wantedQuery, query, from, StateQueries.RowsAPage)
            && _queries.Refusal is { } refused)
        {
            Page = refused;
            Moved = true;
            return;
        }

        _asked = query;
        _from = from;
    }
}
