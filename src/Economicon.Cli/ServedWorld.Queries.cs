// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.HotReload;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What a control client can read of a served world: a page of its state, and what its watches have seen.
/// Reading takes the same host thread between ticks that every other method takes, so a page is of the
/// world as it stands at one tick and never of a world half a tick along.
/// </summary>
internal sealed partial class ServedWorld
{
    // How an agent looks at the world's state (.claude/rules/visibility.md): the same bounded answer every
    // other query of this engine gives, written by the engine's own writer, so a page out of a serve and a
    // page out of that world's snapshot are the same bytes. What the request asked for is checked here, in
    // the host's own words, so a client never gets the wording of an argument a library was handed.
    private void Query(in ControlRequest request, Utf8JsonWriter result)
    {
        var page = StatePage.Of(
            StateLimits.Of(_run.PageSize, SnapshotBounds.LargestLimit),
            (int)TheStartAsked(request, ServedArguments.RowToStartAt, 0),
            TheLimitAsked(request, ServedArguments.RowsInThePage));

        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        result.WritePropertyName("state"u8);
        WriteTheState(result, TheQueryAsked(request, ServedArguments.StateToQuery), page);
        result.WriteEndObject();
    }

    // The engine refuses a query it cannot read by naming what the world does hold, which is what a client
    // needs; what it does not need is the name of the engine function's parameter that .NET appends to an
    // ArgumentException's message, so the sentence before that is what the request is refused with.
    private static InvalidOperationException TheRefusalIn(ArgumentException refused)
    {
        var said = refused.Message;
        var parameter = said.IndexOf(" (Parameter '", StringComparison.Ordinal);
        return new InvalidOperationException(parameter < 0 ? said : said[..parameter], refused);
    }

    // A query is text a client wrote, read here the way every other reader of this engine's state reads one,
    // so what is no query is refused in the same words wherever it came from.
    private static StateQuery TheQueryAsked(in ControlRequest request, ConsoleArgument argument)
    {
        var asked = ControlArguments.Text(request, argument);
        return StateQuery.ReasonItIsNotAQuery(asked, out var query) is { } reason
            ? throw new InvalidOperationException($"'{asked}' is no query: {reason}.")
            : query;
    }

    // Written by Economicon.Sim's own writer into a buffer and handed over whole, so what a client reads is
    // what econ inspect reads of the same state, byte for byte. The buffer is a tool path's allocation
    // between two ticks, not a tick's.
    private void WriteTheState(Utf8JsonWriter result, StateQuery query, StatePage page)
    {
        using var written = new MemoryStream();
        try
        {
            WorldStateJson.Write(_run.World, query, page, written, DecimalNumberPrinter.Text);
        }
        catch (ArgumentException notThere)
        {
            throw TheRefusalIn(notThere);
        }

        result.WriteRawValue(written.GetBuffer().AsSpan(0, (int)written.Length));
    }

    // The watch belongs to the world and not to the connection (goal.md): the request that sets it ends, the
    // world keeps watching for the rest of the run, and the answer says which change to read from so a
    // client sees what its own watch saw and nothing a watch set before it did.
    private void Watch(in ControlRequest request, Utf8JsonWriter result)
    {
        var query = TheQueryAsked(request, ServedArguments.StateToWatch);
        try
        {
            _run.World.Watch(query);
        }
        catch (ArgumentException cannot)
        {
            throw TheRefusalIn(cannot);
        }

        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        result.WriteString("watched"u8, query.ToString());
        result.WriteNumber("from"u8, _run.World.WatchedChangesLogged);
        result.WriteEndObject();
    }

    // What the world's watches have seen, bounded like every other answer: counted from the first change
    // this world ever saw, so the number a client was given when it set its watch still means that change
    // after the world has dropped older ones. A page that starts before the oldest change still held starts
    // at that one instead, which the answer says, so a client can tell it missed some.
    private void Watched(in ControlRequest request, Utf8JsonWriter result)
    {
        var world = _run.World;
        var logged = world.WatchedChangesLogged;
        var oldestHeld = logged - world.WatchedChangeCount;
        var limit = TheLimitAsked(request, ServedArguments.ChangesInThePage);
        var from = long.Clamp(
            TheStartAsked(request, ServedArguments.ChangeToStartAt, oldestHeld), oldestHeld, logged);
        var count = (int)long.Min(limit, logged - from);

        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        result.WriteNumber("total"u8, logged);
        result.WriteNumber("from"u8, from);
        result.WriteStartArray("changes"u8);
        for (var at = from; at < from + count; at++)
        {
            WriteTheChange(result, world.GetWatchedChange((int)(at - oldestHeld)));
        }

        result.WriteEndArray();
        if (from + count < logged)
        {
            result.WriteNumber("next"u8, from + count);
        }
        else
        {
            result.WriteNull("next"u8);
        }

        result.WriteEndObject();
    }

    // What a tunables panel and a developer at the console read a world's knobs out of
    // (work/m5-devtools-console/goal.md, Tunables): every tunable its modules registered with the range a set
    // is held to and the value the next tick will read, in the order the world holds them, which is the order
    // their IDs sort in. The numbers are the whole numbers the values are stored as, the form
    // world:set-tunable takes one in, so what this answers can be typed back without converting anything.
    private void TheTunables(in ControlRequest request, Utf8JsonWriter result)
    {
        var world = _run.World;
        var limit = TheLimitAsked(request, ServedArguments.TunablesInThePage);
        var from = long.Clamp(TheStartAsked(request, ServedArguments.TunableToStartAt, 0), 0, world.TunableCount);
        var count = (int)long.Min(limit, world.TunableCount - from);

        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        result.WriteNumber("total"u8, world.TunableCount);
        result.WriteNumber("from"u8, from);
        result.WriteStartArray("tunables"u8);
        for (var at = (int)from; at < from + count; at++)
        {
            WriteTheTunable(result, world.GetTunable(at));
        }

        result.WriteEndArray();
        if (from + count < world.TunableCount)
        {
            result.WriteNumber("next"u8, from + count);
        }
        else
        {
            result.WriteNull("next"u8);
        }

        result.WriteEndObject();
    }

    private static void WriteTheTunable(Utf8JsonWriter result, in TunableSetting tunable)
    {
        result.WriteStartObject();
        result.WriteString("id"u8, tunable.Id.ToString());
        result.WriteString("type"u8, TheKindGivenAs(tunable.Type));
        result.WriteNumber("minimum"u8, tunable.Minimum);
        result.WriteNumber("maximum"u8, tunable.Maximum);
        result.WriteNumber("value"u8, tunable.Value);
        result.WriteEndObject();
    }

    // What became of every edit to a pack this run watches, bounded the same way: counted from the first
    // reload the run ever had, so a number a client was given still means that reload after the run has
    // dropped older ones. A run that watches no pack has had none, and says so rather than refusing.
    private void Reloads(in ControlRequest request, Utf8JsonWriter result)
    {
        var reloads = _run.Reloads;
        var limit = TheLimitAsked(request, ServedArguments.ReloadsInThePage);
        var from = TheStartAsked(request, ServedArguments.ReloadToStartAt, reloads?.OldestHeld ?? 0);
        ReloadsJson.Write(
            result, _run.TicksRun, reloads?.Page(from, limit) ?? new StateListing<PackReload>(0, 0, limit, []));
    }

    private static void WriteTheChange(Utf8JsonWriter result, in WatchedChange change)
    {
        result.WriteStartObject();
        result.WriteNumber("tick"u8, change.Tick);
        result.WriteString("system"u8, change.System.ToString());
        result.WriteString("module"u8, change.Module.ToString());
        result.WriteString("watched"u8, change.Watched.ToString());
        result.WriteString("changed"u8, change.Changed.ToString());
        if (change.Gone)
        {
            // A watched entity that is gone has no values to compare, which is what tells a client it went.
            result.WriteNull("was"u8);
            result.WriteNull("now"u8);
        }
        else
        {
            result.WriteString("was"u8, change.Was.ToString());
            result.WriteString("now"u8, change.Now.ToString());
        }

        result.WriteEndObject();
    }

    // How many an answer carries at once: what the request asked for, or the scenario's own page size, which
    // is the page a run's report and econ inspect read at. Never more than the largest page any reader of
    // this engine's state answers, so one request cannot ask a serve for a whole world.
    private int TheLimitAsked(in ControlRequest request, ConsoleArgument size)
    {
        var limit = ControlArguments.WholeNumberOrNone(request, size);
        return limit switch
        {
            null => _run.PageSize,
            < 1 or > SnapshotBounds.LargestLimit => throw new InvalidOperationException(
                FormattableString.Invariant(
                    $"a limit of {limit} is outside the 1 to {SnapshotBounds.LargestLimit} this host answers at once.")),
            _ => (int)limit,
        };
    }

    // Where an answer starts, counted from the first of whatever is being read, or where it starts when the
    // request leaves that out.
    private static long TheStartAsked(in ControlRequest request, ConsoleArgument start, long whenLeftOut)
    {
        var from = ControlArguments.WholeNumberOrNone(request, start);
        return from is < 0 or > int.MaxValue
            ? throw new InvalidOperationException(FormattableString.Invariant(
                $"{from} is nowhere to start at: {start.Means}"))
            : from ?? whenLeftOut;
    }
}
