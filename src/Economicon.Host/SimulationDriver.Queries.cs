// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Host;

/// <summary>
/// One state query of the running world, answered by the simulation owner between two ticks: the frame
/// thread queues it and reads the JSON back, and the stores are read only here, where no tick is changing
/// them (goal.md, *Never from live state*).
/// </summary>
internal sealed partial class SimulationDriver
{
    // One query at a time, through four states so the frame thread never reads a buffer the simulation
    // thread is writing and never overwrites a query it has not read the answer of. The query and the page
    // are written while the slot is being filled and published by the move to QueryToAnswer, so the
    // simulation thread that reads that state sees both.
    private const int NoQuery = 0;
    private const int QueryBeingQueued = 1;
    private const int QueryToAnswer = 2;
    private const int AnswerToRead = 3;

    private int _queryState;
    private StateQuery _query;
    private StatePage _queryPage;
    private long _queryTick;
    private int _answerLength;
    private string? _queryRefused;

    /// <summary>Ask for the answer to one query at the next boundary, running no tick for it.</summary>
    internal void QueueStateQuery(StateQuery query, StatePage page)
    {
        CheckFault();
        if (_session.WriteState is null)
        {
            throw new InvalidOperationException("This session answers no state query.");
        }

        if (_stopping)
        {
            throw new InvalidOperationException("Simulation is stopping.");
        }

        if (Interlocked.CompareExchange(ref _queryState, QueryBeingQueued, NoQuery) != NoQuery)
        {
            throw new InvalidOperationException(
                "A state query is already queued. Read its answer before asking another.");
        }

        _query = query;
        _queryPage = page;
        Volatile.Write(ref _queryState, QueryToAnswer);
        _wake.Set();
    }

    /// <summary>
    /// Read the answer and the boundary it is of, once. The span reads the driver's own buffer, which the
    /// next query queued writes over, so copy what is wanted before queueing another.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The world could not answer that query, or the answer was larger than the buffer the host holds at
    /// once. Either way the slot is free again, so another query may be queued.
    /// </exception>
    internal bool TryReadStateQuery(out long tick, out ReadOnlySpan<byte> answer)
    {
        CheckFault();
        if (Volatile.Read(ref _queryState) != AnswerToRead)
        {
            tick = NoAnswer;
            answer = default;
            return false;
        }

        if (_queryRefused is { } why)
        {
            Volatile.Write(ref _queryState, NoQuery);
            throw new InvalidOperationException(why);
        }

        tick = _queryTick;
        answer = _answer.GetBuffer().AsSpan(0, _answerLength);
        Volatile.Write(ref _queryState, NoQuery);
        return true;
    }

    // Between two ticks, where a store may be read: the same place the state hash is taken, so a query and a
    // hash asked together are both of the boundary the simulation is standing at.
    private void AnswerTheStateQuery()
    {
        if (Volatile.Read(ref _queryState) != QueryToAnswer || _session.WriteState is not { } write)
        {
            return;
        }

        _queryRefused = null;
        _answer.SetLength(0);
        try
        {
            write(_query, _queryPage, _answer);
            if (_answer.Length > _answerBytes)
            {
                _queryRefused = string.Create(CultureInfo.InvariantCulture,
                    $"The answer to '{_query}' is {_answer.Length} bytes, above the {_answerBytes} this host holds at once. Ask for a smaller page.");

                // Writing it grew the buffer past what this host holds; give the room back, so a client that
                // asked for too much leaves no larger buffer behind for the rest of the run.
                _answer.SetLength(0);
                _answer.Capacity = _answerBytes;
            }
        }
        catch (ArgumentException cannot)
        {
            // A query is a client's own text: a world that cannot answer it refuses the query, as every
            // other reader of this engine's state does, and does not fault the simulation.
            _queryRefused = WithoutTheParameterName(cannot.Message);
        }

        _answerLength = (int)_answer.Length;
        _queryTick = BoundaryItStandsAt;
        Volatile.Write(ref _queryState, AnswerToRead);
    }

    // The engine names what the world does hold, which is what a client needs; what it does not need is the
    // name of the engine function's parameter that .NET appends to an ArgumentException's message, so the
    // sentence before that is what the query is refused with (as ServedWorld.Queries.cs does for a serve).
    private static string WithoutTheParameterName(string said)
    {
        var parameter = said.IndexOf(" (Parameter '", StringComparison.Ordinal);
        return parameter < 0 ? said : said[..parameter];
    }
}
