// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Persistence;
using Economicon.Session;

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

    // Kept from one snapshot to the next: a second snapshot of the same world goes into the buffers the
    // first grew, which is what WorldSnapshot.TakeAgain is for.
    private WorldSnapshot? _snapshot;

    private (string Name, ControlMethod Method)[] TheMethodsOverTheRun() =>
    [
        (ServedMethods.Stop.Name, Stop),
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

        var file = RunFiles.SnapshotAt(_snapshot.Tick);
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
