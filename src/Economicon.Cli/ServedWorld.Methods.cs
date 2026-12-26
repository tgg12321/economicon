// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What a control client can ask a served world to do. Every method here runs on the host thread between
/// ticks, with nothing else touching the world, and answers with where the world now is.
/// </summary>
internal sealed partial class ServedWorld
{
    // The size a snapshot's stores are written in, the one a replay's snapshots already use
    // (ReplayFormat.SnapshotChunkSizeBytes), so a snapshot out of a serve reads back like any other.
    private const int SnapshotChunkBytes = 256 * 1024;

    // The slot the orders a client sends are submitted from. A serve answers one client, so they all come
    // from the first player slot; another slot becomes an argument of its own when a serve hosts more than one.
    private const int TheClientsSlot = 0;

    private readonly FieldRasterizer _rasterizer = new();
    private readonly PngEncoder _encoder = new();

    // Every file a client asks this serve to write is numbered in the order it was asked for: a run folder
    // never writes over a file it already holds (RunFolder.CreateFile), and two requests at one tick are two
    // files a reader can tell apart and put in order.
    private int _filesWritten;

    // The bytes of a set-tunable command, written again for each request rather than allocated per request:
    // a serve may take a great many sets, and a set is always the same seventeen bytes.
    private readonly ByteWriter _set = new(SetTunable.ByteCount);

    // Kept from one snapshot to the next: a second snapshot of the same world goes into the buffers the
    // first grew, which is what WorldSnapshot.TakeAgain is for.
    private WorldSnapshot? _snapshot;

    private string? _tickFailure;

    private RunnableEntry[] TheMethodsOverTheRun()
    {
        RunnableEntry[] overTheRun =
        [
            new(ServedMethods.ReadSetting, ReadASetting),
            new(ServedMethods.ResetSetting, ResetASetting),
            new(ServedMethods.SetSetting, SetASetting),
            new(ServedMethods.Settings, Settings),
            new(ServedMethods.Stop, Stop),
            new(ServedMethods.Console, TheConsoleCommands),
            new(ServedMethods.FieldImage, FieldImage),
            new(ServedMethods.Query, Query),
            new(ServedMethods.Reloads, Reloads),
            new(ServedMethods.RunTo, RunTo),
            new(ServedMethods.SetTunable, SetATunable),
            new(ServedMethods.Snapshot, Snapshot),
            new(ServedMethods.StateHash, StateHash),
            new(ServedMethods.Step, Step),
            new(ServedMethods.SubmitCommand, SubmitACommand),
            new(ServedMethods.Tick, Tick),
            new(ServedMethods.Tunables, TheTunables),
            new(ServedMethods.Watch, Watch),
            new(ServedMethods.Watched, Watched),
        ];

        // Pictures only where presentation views were handed in, and the screen's methods only where a screen
        // was. A serve handed neither has nothing to draw and no tree to answer from, and leaving the methods
        // out is what keeps a picture from reaching graphics at all: there is no code path from such a serve
        // to a renderer (T7, criterion 2). It also keeps ServedMethods.OfAServedWorld honest, since every
        // name it lists is one that every serve answers (CallCommandTests).
        var screen = TheScreenMethods();
        if (_views.Length > 0)
        {
            overTheRun = [.. overTheRun, new RunnableEntry(ServedMethods.Screenshot, Screenshot)];
        }

        return screen.Count == 0 ? overTheRun : [.. overTheRun, .. screen.Select(AsDeclared)];
    }

    // A screen method as the registry holds it: the wiring every program that serves a screen shares gives
    // its methods by name (ScreenControl.MethodsFor), and the declaration econ call prints for that name is
    // ServedScreen's. A name with no declaration is a drift between the two and fails the serve here rather
    // than leaving a client a method nothing documents.
    private static RunnableEntry AsDeclared((string Name, ControlMethod Method) method) =>
        new(
            ServedMethods.Named(method.Name)
                ?? throw new InvalidOperationException(
                    $"The screen wiring gave a method named '{method.Name}', which the control API declares "
                    + "nothing for."),
            method.Method);

    private void Tick(in ControlRequest _, Utf8JsonWriter result) => WriteWhereTheWorldIs(result);

    // How an agent checks that two runs of the same requests left the same world (visibility rule): the hash
    // of the state as it stands, not of the tick the run last closed, so it answers for a world between ticks.
    private void StateHash(in ControlRequest _, Utf8JsonWriter result)
    {
        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        ReportJson.Hash(result, "stateHash", _run.World.StateHashNow());
        result.WriteEndObject();
    }

    // How an agent gets a world to the tick it wants to look at without sending a step a tick. A world runs
    // forward only, so a tick already gone by cannot be reached from here and is refused rather than
    // answered with a world that moved: the tick it is at is the tick it was asked for, or nothing changed.
    private void RunTo(in ControlRequest request, Utf8JsonWriter result)
    {
        RefuseAfterAFailedTick();
        var tick = ControlArguments.WholeNumber(request, ServedArguments.TickToRunTo);
        if (tick < _run.TicksRun)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"tick {tick} is behind the world, which is at tick {_run.TicksRun}; a world only runs forward."));
        }

        while (_run.TicksRun < tick)
        {
            RunOneTick();
        }

        WriteWhereTheWorldIs(result);
    }

    // The one thing that changes a tunable is a command of the engine's own type (Economicon.Sim.Tunables),
    // so a client's set is built into that command's payload and submitted like any other order: the tick it
    // lands in applies it before the systems that read it run, and the run's recording holds it. What the
    // world would refuse a tick later is refused to the client now, in the engine's own words, because a
    // command rejected inside a tick is a no-op nobody is listening for.
    private void SetATunable(in ControlRequest request, Utf8JsonWriter result)
    {
        var id = new NamespacedId(ControlArguments.Text(request, ServedArguments.TunableToSet));
        var type = TheKindOfValue(ControlArguments.Text(request, ServedArguments.ValueTypeToSet));
        var value = ControlArguments.WholeNumber(request, ServedArguments.ValueToSet);
        var tunable = WhatTheWorldRegistered.TheTunable(_run.World, id)
            ?? throw new InvalidOperationException(
                $"'{id}' is no tunable of this world ({Tunables.NoSuchTunable}): it has "
                + $"{WhatTheWorldRegistered.ItsTunables(_run.World, _run.PageSize)}.");

        if (tunable.Type != type)
        {
            throw new InvalidOperationException(
                $"tunable '{id}' holds {TheWordFor(tunable.Type)}, not {TheWordFor(type)} ({Tunables.WrongType}).");
        }

        if (value < tunable.Minimum || value > tunable.Maximum)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"{value} is outside tunable '{id}', which holds {tunable.Minimum} to {tunable.Maximum} ({Tunables.OutOfRange})."));
        }

        _set.Clear();
        SetTunable.Write(_set, type == TunableValueType.Fixed
            ? SetTunable.Of(id, Fixed64.FromRaw(value))
            : SetTunable.Of(id, value));
        WriteWhereTheOrderLanded(result, new NamespacedId(Tunables.CommandType), _set.Written);
    }

    // A command a client sends is external data, held to the boundary a scenario file's own orders are held
    // to (ScriptedCommands): a type no module of this world registered, and bytes that are not that type's
    // input, are refused here rather than queued for a tick that would drop them silently.
    private void SubmitACommand(in ControlRequest request, Utf8JsonWriter result)
    {
        var type = new NamespacedId(ControlArguments.Text(request, ServedArguments.CommandToSubmit));
        if (type == new NamespacedId(ContentReloads.CommandType))
        {
            throw new InvalidOperationException(
                $"'{type}' is a command only the host may submit after preparing a reload candidate.");
        }

        var payload = ThePayloadBytes(ControlArguments.Text(request, ServedArguments.PayloadToSubmit));
        if (!WhatTheWorldRegistered.TheCommandType(_run.World, type))
        {
            throw new InvalidOperationException(
                $"'{type}' is no command type of this world: it registers "
                + $"{WhatTheWorldRegistered.ItsCommandTypes(_run.World, _run.PageSize)}.");
        }

        if (!_run.World.CommandPayloadReads(type, payload))
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"a payload of {payload.Length} bytes does not read as the input of command type '{type}'."));
        }

        WriteWhereTheOrderLanded(result, type, payload);
    }

    // Where an order landed, which is what a client needs to look at what it did: the tick that will apply
    // it, and the slot and sequence this run's report and its refusals name it by. The sequence is read
    // before the order is sent, because sending is what spends it.
    private void WriteWhereTheOrderLanded(Utf8JsonWriter result, NamespacedId type, ReadOnlySpan<byte> payload)
    {
        var sequence = _run.Session.NextSequenceFor(TheClientsSlot);
        var queuedForTick = _run.Submit(TheClientsSlot, type, payload);

        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        result.WriteNumber("queuedForTick"u8, queuedForTick);
        result.WriteNumber("slot"u8, TheClientsSlot);
        result.WriteNumber("sequence"u8, sequence);
        result.WriteEndObject();
    }

    // The words the engine's own reader of a set uses for the type byte, which is all a client has to say
    // which kind of number it means (Economicon.Sim.SetTunable).
    private static TunableValueType TheKindOfValue(string word) => word switch
    {
        "whole" => TunableValueType.Whole,
        "rate" => TunableValueType.Fixed,
        _ => throw new InvalidOperationException(
            $"'{word}' is no kind of tunable value: a tunable holds 'whole', a whole number, or 'rate', a rate."),
    };

    private static string TheWordFor(TunableValueType type) => type == TunableValueType.Fixed
        ? "a rate"
        : "a whole number";

    // The word a set names this kind of value by, which is what world:tunables answers a tunable's type as:
    // what a panel or a developer reads there is what world:set-tunable takes back.
    private static string TheKindGivenAs(TunableValueType type) => type == TunableValueType.Fixed
        ? "rate"
        : "whole";

    // The form a payload reaches the engine in until command types have a text form of their own, which is
    // the form a scenario file writes one in (ScenarioFile.Commands).
    private static byte[] ThePayloadBytes(string text)
    {
        try
        {
            return Convert.FromHexString(text);
        }
        catch (FormatException notHex)
        {
            throw new InvalidOperationException(
                $"'{text}' must be the payload's bytes in hexadecimal, two digits a byte: {notHex.Message}",
                notHex);
        }
    }

    // How an agent keeps a world it can come back to, and how a serve hands one to anything that reads a
    // saved world. The copy is taken on the host thread, between ticks, which is the only place a world may
    // be copied at all, and it goes into the run folder beside everything else this run left.
    private void Snapshot(in ControlRequest _, Utf8JsonWriter result)
    {
        if (_snapshot is null)
        {
            _snapshot = WorldSnapshot.Of(_run.World);
        }
        else
        {
            _snapshot.TakeAgain();
        }

        var file = RunFiles.SnapshotAt(_snapshot.Tick, ++_filesWritten);
        using (var writing = _run.Folder.CreateFile(file))
        {
            _snapshot.WriteTo(writing, SnapshotChunkBytes);
        }

        var path = _run.Folder.PathOf(file);
        result.WriteStartObject();
        result.WriteNumber("tick"u8, _snapshot.Tick);
        result.WriteString("path"u8, path);
        result.WriteNumber("bytes"u8, new FileInfo(path).Length);
        result.WriteNumber("stores"u8, _snapshot.StoreCount);
        result.WriteNumber("queuedCommands"u8, _snapshot.QueuedCommandCount);
        result.WriteEndObject();
    }

    // Grids can be pictures (.claude/rules/visibility.md): map-like state is looked at as a picture of the
    // world's own cells, drawn between ticks and leaving the world's state and its hashes untouched. The
    // scale goes in the answer rather than the file, because a picture is never read without it.
    private void FieldImage(in ControlRequest request, Utf8JsonWriter result)
    {
        var store = new NamespacedId(ControlArguments.Text(request, ServedArguments.StoreToDraw));
        var column = ControlArguments.WholeNumber(request, ServedArguments.ColumnToDraw);
        if (column is < 0 or > int.MaxValue)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"column {column} is no column of store '{store}': columns are numbered from 0."));
        }

        var image = TheImageOf(store, (int)column);
        var file = RunFiles.FieldImageOf(store, (int)column, _run.TicksRun, ++_filesWritten);
        using (var writing = _run.Folder.CreateFile(file))
        {
            _encoder.Write(writing, image.Description.Width, image.Description.Height, image.Pixels);
        }

        var path = _run.Folder.PathOf(file);
        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        result.WriteString("path"u8, path);
        result.WriteNumber("bytes"u8, new FileInfo(path).Length);
        result.WritePropertyName("image"u8);
        WriteTheScale(result, image.Description);
        result.WriteEndObject();
    }

    // Written by Economicon.Core's own writer into a buffer and handed over whole, so the scale beside a
    // picture in an answer is the scale everything else shows beside a field image, written in one place.
    // The buffer is a tool path's allocation between two ticks, not a tick's.
    // What cannot be drawn is refused in the world's words, like a query the world cannot read: the name the
    // engine gave its own parameter is no part of what a client asked for (see TheRefusalIn).
    // A column of decimal numbers is coloured by this assembly's own drawing, which no tier bars from the
    // arithmetic a scale over them takes (DecimalFieldImage).
    private FieldImage TheImageOf(NamespacedId store, int column)
    {
        try
        {
            return GridStoreImage.Of(_rasterizer, _run.World, store, column, DecimalFieldImage.Of);
        }
        catch (ArgumentException cannot)
        {
            throw TheRefusalIn(cannot);
        }
    }

    private static void WriteTheScale(Utf8JsonWriter result, FieldImageDescription description)
    {
        using var written = new MemoryStream();
        FieldImageJson.Write(description, written);
        result.WriteRawValue(written.GetBuffer().AsSpan(0, (int)written.Length));
    }

    private void Step(in ControlRequest _, Utf8JsonWriter result)
    {
        RunOneTick();
        WriteWhereTheWorldIs(result);
    }

    private void Stop(in ControlRequest _, Utf8JsonWriter result)
    {
        // Read by the host thread itself, which has answered this request before it looks: the client gets
        // the tick the world stopped at, and nothing is served after that.
        _server.Stop();
        WriteWhereTheWorldIs(result);
    }

    // A tick that failed ends the request, not the serve: the client is told where the world stopped and
    // the world stays there (.claude/rules/visibility.md: an error says which world, tick, system and module).
    private void RunOneTick()
    {
        RefuseAfterAFailedTick();
        if (_run.AdvanceTick())
        {
            return;
        }

        if (_run.BrokenRules.Count > 0)
        {
            _tickFailure = string.Join("; ", _run.BrokenRules.Select(failed => FormattableString.Invariant(
                $"the world stopped at tick {failed.Tick}, breaking rule '{failed.Invariant}' in '{failed.Source}' of module '{failed.Module}': {failed.Message}")));
        }
        else
        {
            var failed = _run.Errors[^1];
            _tickFailure = FormattableString.Invariant(
                $"the world stopped at tick {failed.Tick}, in system '{failed.System}' of module '{failed.Module}': {failed.Message}");
        }

        RefuseAfterAFailedTick();
    }

    private void RefuseAfterAFailedTick()
    {
        if (_tickFailure is not null)
        {
            throw new InvalidOperationException(_tickFailure);
        }
    }

    private void WriteWhereTheWorldIs(Utf8JsonWriter result)
    {
        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        if (WorldFaultReport.Of(_run.World.Fault) is { } fault)
        {
            result.WritePropertyName("fault"u8);
            JsonSerializer.Serialize(result, fault, EconJsonContext.Default.WorldFaultReport);
        }
        result.WriteEndObject();
    }
}
