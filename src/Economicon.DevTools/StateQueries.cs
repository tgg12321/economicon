// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Host;

namespace Economicon.DevTools;

/// <summary>
/// The tools' way of asking a running game what state its world holds: one query queued for the host's
/// simulation owner, answered between two ticks and read back on a later frame, which is the one path a game
/// or a mod has (<see cref="GameHost.QueueStateQuery"/>). Nothing here reads a store: the answer is written
/// by the world's own writer where no tick is in flight, so the tools show state of one tick boundary and
/// never of a tick in progress (work/m5-inspector-profiler/goal.md, <i>Never from live state</i>). Call
/// these between frames, on the thread that owns the host.
/// </summary>
/// <remarks>
/// <b>Nothing here waits for the simulation.</b> A query is queued and left; the answer is taken by
/// <see cref="ReadWhatTheRunAnswered"/> on a later frame, as a time control's boundary is
/// (<see cref="TimeControls"/>). One query is outstanding at a time, which is what the host allows, so
/// another is refused while this one is unanswered rather than queued.
/// <para>
/// A query is text a person typed, so every way it can fail is answered rather than thrown: a text that
/// names no state, a store or def the world does not hold, an answer past the bytes held at once, and a game
/// whose composition code bound no state writer all leave a <see cref="Refusal"/> for the panel to show and
/// the run going on.
/// </para>
/// </remarks>
public sealed class StateQueries
{
    /// <summary>
    /// How many rows, fields or components one answer holds, which is what the inspector shows at once and
    /// what its paging steps by. A page a panel shows at a glance; whoever wants more reads the same query
    /// through the control API (work/m5-inspector-profiler/progress.md, T4, the decision record).
    /// </summary>
    public const int RowsAPage = 16;

    /// <summary>
    /// How many samples one plot reads of its series at a time, which is also the most rows any one answer
    /// the tools ask for may hold. A plot walks the whole history its series holds a page of this many at a
    /// time and then follows its newest page, so the number is what a plot costs in answer bytes rather than
    /// what a person reads (work/m5-inspector-profiler/progress.md, T6, the decision record).
    /// </summary>
    public const int SamplesAPlotReads = 128;

    /// <summary>
    /// The most bytes of answer the tools hold at once, the same as the host writes into by default
    /// (<see cref="GameHost.DefaultStateAnswerBytes"/>). A larger answer is refused naming the limit, as the
    /// host refuses one past its own buffer, rather than being shown in part.
    /// </summary>
    public const int MostAnswerBytes = GameHost.DefaultStateAnswerBytes;

    private readonly GameHost _host;
    private readonly byte[] _answer = new byte[MostAnswerBytes];
    private readonly StateLimits _limits = StateLimits.Of(RowsAPage, SamplesAPlotReads);

    private int _answerLength;
    private bool _asked;

    /// <summary>The state queries of <paramref name="host"/>'s run, with nothing asked yet.</summary>
    /// <param name="host">The host whose simulation owner answers them.</param>
    public StateQueries(GameHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
    }

    /// <summary>Whether a query has been queued and the run has not answered it yet.</summary>
    public bool Waiting => _asked;

    /// <summary>
    /// The frame report of the run these queries are of, which the profiler reads the frame's passes off
    /// (<see cref="ProfilerPanel"/>). It is here because this is the tools' one handle on the host they are
    /// open over: a game composes the tools with these queries and with nothing else of its run.
    /// </summary>
    internal HostFrameReport Frames => _host.Report;

    /// <summary>The query the last answer was of, as it was asked, or the empty text before the first.</summary>
    public string Asked { get; private set; } = string.Empty;

    /// <summary>The row, field or component the last answer started at.</summary>
    public int From { get; private set; }

    /// <summary>
    /// The tick boundary the answer now held was of, or -1 before the first answer. Not a per-frame number:
    /// it stays while the tools go on showing that answer and the run runs on.
    /// </summary>
    public long AnsweredAt { get; private set; } = -1;

    /// <summary>
    /// Why the last ask or read was refused, or null when it was not. The reason is the engine's own where
    /// the world refused the query, so the tools say what the CLI would.
    /// </summary>
    public string? Refusal { get; private set; }

    /// <summary>
    /// The answer now held, as the JSON the world's writer wrote, empty before the first answer. Memory and
    /// not a span because reading the answer is reading JSON, and a JSON document is read from memory.
    /// </summary>
    public ReadOnlyMemory<byte> Answer => _answer.AsMemory(0, _answerLength);

    /// <summary>
    /// Asks the run for <paramref name="query"/> from <paramref name="from"/>, and answers whether it was
    /// queued. A text that names no state, a query already outstanding and a game that answers none leave
    /// <see cref="Refusal"/> saying so.
    /// </summary>
    /// <param name="query">The query as a state query is written (<c>docs/formats/state-query.md</c>).</param>
    /// <param name="from">The row, field or component the page starts at, 0 for the first page.</param>
    public bool Ask(string query, int from)
    {
        if (_asked)
        {
            Refusal = "The run has not answered the last query yet.";
            return false;
        }

        if (StateQuery.ReasonItIsNotAQuery(query, out var parsed) is { } wrong)
        {
            Refusal = wrong;
            return false;
        }

        return this.Ask(parsed, query, int.Max(from, 0), RowsAPage);
    }

    /// <summary>
    /// The same for a query already read from its text, a page of <paramref name="size"/> rows at a time.
    /// Allocates nothing, which is what lets a plot ask for its series on frame after frame
    /// (<see cref="MetricPlots"/>); reading the text of a query splits it and so allocates.
    /// </summary>
    /// <param name="query">The query, already read.</param>
    /// <param name="asText">The text it was read from, which <see cref="Asked"/> is left saying.</param>
    /// <param name="from">The row, component or sample the page starts at.</param>
    /// <param name="size">How many of them the answer may hold, up to <see cref="SamplesAPlotReads"/>.</param>
    internal bool Ask(StateQuery query, string asText, int from, int size)
    {
        if (_asked)
        {
            Refusal = "The run has not answered the last query yet.";
            return false;
        }

        try
        {
            _host.QueueStateQuery(query, StatePage.Of(_limits, int.Max(from, 0), size));
        }
        catch (InvalidOperationException stopped)
        {
            // A game whose composition code bound no state writer, or a run on its way down: the reason is
            // the host's own, and the tools go on showing whatever they last read.
            Refusal = stopped.Message;
            return false;
        }

        Asked = asText;
        From = int.Max(from, 0);
        Refusal = null;
        _asked = true;
        return true;
    }

    /// <summary>
    /// Takes whatever the run has answered the query the tools are waiting on, and answers whether an answer
    /// arrived. A frame with nothing outstanding reads nothing. A world that refused the query, and an
    /// answer past <see cref="MostAnswerBytes"/>, leave <see cref="Refusal"/> and no answer, and another
    /// query may be asked either way; an answer that did arrive clears whatever <see cref="Refusal"/> held.
    /// </summary>
    public bool ReadWhatTheRunAnswered()
    {
        if (!_asked)
        {
            return false;
        }

        try
        {
            if (!_host.TryReadStateQuery(out var tick, out var answer))
            {
                return false;
            }

            _asked = false;
            if (answer.Length > _answer.Length)
            {
                Refusal = string.Create(
                    CultureInfo.InvariantCulture,
                    $"The answer is {answer.Length} bytes and the tools hold {_answer.Length} at once.");
                return false;
            }

            answer.CopyTo(_answer);
            _answerLength = answer.Length;
            AnsweredAt = tick;

            // The channel carries one refusal at a time, as it carries one query: an answer arriving means
            // the asking that was refused is over, so the reason goes with it rather than standing on the
            // channel for whichever tool reads next.
            Refusal = null;
            return true;
        }
        catch (ArgumentException refused)
        {
            // What the world does not hold: a store, def or series of that name, or a shape that store
            // cannot answer. The message names what it does hold, a page of it, which is what a panel shows.
            _asked = false;
            Refusal = refused.Message;
            return false;
        }
        catch (InvalidOperationException refused)
        {
            // An answer larger than the buffer the host itself holds at once, or a run stopping under it.
            _asked = false;
            Refusal = refused.Message;
            return false;
        }
    }
}
