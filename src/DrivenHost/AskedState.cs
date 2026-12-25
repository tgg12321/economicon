// SPDX-License-Identifier: AGPL-3.0-only

// A composition root's own control wiring, compiled into every program that serves a game host, as the rest
// of this folder is (src/DrivenHost/DrivenTicks.cs says why).

using System.Text.Json;
using Economicon.Core;
using Economicon.Session;

namespace Economicon.DrivenHost;

/// <summary>
/// The state one <c>world:query</c> request asked a hosted run for: the query itself and the page of it. The
/// argument names are the ones the shipped client already knows for a served world, so one catalogue reaches
/// a window and a serve alike, and what is no query is refused in the words every other reader of this
/// engine's state refuses it in.
/// </summary>
internal static class AskedState
{
    // How much of its state one answer carries. A host answers the page a client asks for, bounded the way
    // every other reader of this engine's state bounds one: the default is what a client that names no limit
    // gets, and the largest is what one request may ask a window for at once.
    private const int DefaultStateRows = 20;
    private const int LargestStateRows = 1_000;

    /// <summary>What one request asked to read, or a refusal naming what it must say.</summary>
    internal static (StateQuery Query, StatePage Page) In(in ControlRequest request)
    {
        var (asked, from, limit) = StateArguments(request);
        if (asked is null)
        {
            throw new InvalidOperationException(
                $"this run needs the state to read, named 'query', in the form {StateQuery.Form}.");
        }

        if (StateQuery.ReasonItIsNotAQuery(asked, out var query) is { } reason)
        {
            throw new InvalidOperationException($"'{asked}' is no query: {reason}.");
        }

        var limits = StateLimits.Of(DefaultStateRows, LargestStateRows);
        return (query, StatePage.Of(limits, RowsFit(from ?? 0, "from"), limit is null ? null : RowsFit(limit.Value, "limit")));
    }

    private static int RowsFit(long rows, string named) =>
        rows is < 0 or > LargestStateRows
            ? throw new InvalidOperationException(FormattableString.Invariant(
                $"a '{named}' of {rows} is outside the 0 to {LargestStateRows} rows this run answers at once."))
            : (int)rows;

    private static (string? Query, long? From, long? Limit) StateArguments(in ControlRequest request)
    {
        if (!AskedArguments.TryOpen(request, out var reader))
        {
            return (null, null, null);
        }

        string? asked = null;
        long? from = null;
        long? limit = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var queried = reader.ValueTextEquals("query"u8);
            var starting = reader.ValueTextEquals("from"u8);
            var limited = reader.ValueTextEquals("limit"u8);
            if (!reader.Read())
            {
                break;
            }

            if (queried)
            {
                asked = reader.GetString();
            }
            else if (starting)
            {
                from = RowsRead(ref reader, "from");
            }
            else if (limited)
            {
                limit = RowsRead(ref reader, "limit");
            }
            else
            {
                reader.Skip();
            }
        }

        return (asked, from, limit);
    }

    private static long RowsRead(ref Utf8JsonReader reader, string named) =>
        reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var rows)
            ? rows
            : throw new InvalidOperationException($"a '{named}' is a whole number of rows.");
}
