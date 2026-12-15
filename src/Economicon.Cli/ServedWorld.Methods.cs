// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Session;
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

    private readonly FieldRasterizer _rasterizer = new();
    private readonly PngEncoder _encoder = new();

    // Every file a client asks this serve to write is numbered in the order it was asked for: a run folder
    // never writes over a file it already holds (RunFolder.CreateFile), and two requests at one tick are two
    // files a reader can tell apart and put in order.
    private int _filesWritten;

    // Kept from one snapshot to the next: a second snapshot of the same world goes into the buffers the
    // first grew, which is what WorldSnapshot.TakeAgain is for.
    private WorldSnapshot? _snapshot;

    private (string Name, ControlMethod Method)[] TheMethodsOverTheRun() =>
    [
        (ServedMethods.Stop.Name, Stop),
        (ServedMethods.FieldImage.Name, FieldImage),
        (ServedMethods.RunTo.Name, RunTo),
        (ServedMethods.Snapshot.Name, Snapshot),
        (ServedMethods.StateHash.Name, StateHash),
        (ServedMethods.Step.Name, Step),
        (ServedMethods.Tick.Name, Tick),
    ];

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
        var tick = ControlArguments.WholeNumber(request, ServedMethods.TickToRunTo);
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
        var store = new NamespacedId(ControlArguments.Text(request, ServedMethods.StoreToDraw));
        var column = ControlArguments.WholeNumber(request, ServedMethods.ColumnToDraw);
        if (column is < 0 or > int.MaxValue)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"column {column} is no column of store '{store}': columns are numbered from 0."));
        }

        var image = GridStoreImage.Of(_rasterizer, _run.World, store, (int)column);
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
        _stopping = true;
        WriteWhereTheWorldIs(result);
    }

    // A tick that failed ends the request, not the serve: the client is told where the world stopped and
    // the world stays there (.claude/rules/visibility.md: an error says which world, tick, system and module).
    private void RunOneTick()
    {
        if (_run.AdvanceTick())
        {
            return;
        }

        var failed = _run.Errors[^1];
        throw new InvalidOperationException(FormattableString.Invariant(
            $"the world stopped at tick {failed.Tick}, in system '{failed.System}' of module '{failed.Module}': {failed.Message}"));
    }

    private void WriteWhereTheWorldIs(Utf8JsonWriter result)
    {
        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        result.WriteEndObject();
    }
}
