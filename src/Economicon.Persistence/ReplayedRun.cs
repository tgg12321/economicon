// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// A recorded run played back (design doc, section 6): the world rebuilt from a <see cref="Replay"/> alone,
/// the logged commands handed to it tick by tick, and the state hash of every checkpoint the recording holds
/// compared with the hash the playback reaches.
/// </summary>
/// <remarks>
/// <para>
/// The commands go straight into <see cref="World.Submit(in Command)"/>: a replay is one world's own command
/// stream in the order that world queued it, so nothing of a multiplayer session stands between the log and
/// the world. The host brings the services a run does not depend on (<see cref="ReplayWorldHost"/>), and the
/// world hashes every store at every tick, so a tool comparing two playbacks can narrow a difference to the
/// store that moved.
/// </para>
/// <para>
/// A playback is resumable: <see cref="PlayTo"/> stops after the tick it is given and hands back
/// <see cref="World"/> to read, and another call carries on from there. That is what a bisecting comparison
/// of two runs walks with.
/// </para>
/// </remarks>
public sealed class ReplayedRun
{
    // A playback times no tick and compares the hash of the tick it has just run, so the world keeps one of
    // each, as a scenario run does.
    // What a refusal says differs, which is also what its reader groups by.
    private const string TheModuleList = "module list";

    private const int TheLatestTickAlone = 1;
    private const int TheLatestHashTickAlone = 1;

    // CommandLogReader and Command are ref structs, which no field may hold, so the log is read once here
    // into records and one array of payload bytes. A tick of the playback then reads it and allocates nothing.
    private readonly LoggedCommand[] _commands;
    private readonly byte[] _payloads;
    private readonly IReadOnlyList<ReplayCheckpoint> _checkpoints;
    private readonly long _checkpointInterval;
    private readonly RejectedCommand[] _rejections = new RejectedCommand[RejectionsKept];
    private int _rejectionsKept;
    private int _nextCommand;
    private int _nextCheckpoint;

    private ReplayedRun(Replay replay, World world, LoggedCommand[] commands, byte[] payloads)
    {
        World = world;
        _commands = commands;
        _payloads = payloads;
        _checkpoints = replay.Checkpoints;
        _checkpointInterval = replay.WorldInputs.CheckpointInterval;

        // The run that recorded the replay took a checkpoint of its last tick, whichever tick that was.
        Ticks = _checkpoints.Count == 0 ? 0 : _checkpoints[^1].Tick + 1;
    }

    /// <summary>
    /// How many of the recording's commands a playback keeps for its caller to read
    /// (<see cref="Rejections"/>), however many it refused (<see cref="Rejected"/>).
    /// </summary>
    public const int RejectionsKept = 64;

    /// <summary>The world the replay is being played back in, to read at the tick it stands at.</summary>
    public World World { get; }

    /// <summary>
    /// One past the last tick the replay recorded, where a playback leaves the world standing. A replay from
    /// a seed recorded that many ticks; one from a snapshot recorded the ticks from its snapshot's tick on.
    /// </summary>
    public long Ticks { get; }

    /// <summary>How many of the recording's checkpoints this playback has compared so far.</summary>
    public int CheckpointsCompared { get; private set; }

    /// <summary>
    /// How many of the recording's commands the world refused over the ticks played so far. A run refuses
    /// its own commands by its own validation, so a playback that reached the recording's hashes refuses
    /// the same ones.
    /// </summary>
    public int Rejected { get; private set; }

    /// <summary>
    /// The refused commands the playback kept, in the order the ticks refused them, up to
    /// <see cref="RejectionsKept"/> of the <see cref="Rejected"/> there were.
    /// </summary>
    public ReadOnlySpan<RejectedCommand> Rejections => _rejections.AsSpan(0, _rejectionsKept);

    /// <summary>The first checkpoint whose hashes differ, or null while the playback matches.</summary>
    public ReplayDifference? FirstDifference { get; private set; }

    /// <summary>
    /// The hash the playback made at the last checkpoint it compared, which is where its hash trail ends;
    /// 0 before it has compared one.
    /// </summary>
    public ulong LastPlayedHash { get; private set; }

    /// <summary>
    /// Rebuilds the world the replay recorded, ready at the first tick it recorded: tick 0, or the tick of
    /// the snapshot the recording started from, restored into the world before a tick of the playback runs.
    /// The modules are asked for by id, so a caller supplies them however it holds them - a catalog, a mod's
    /// own list - without this assembly knowing of it.
    /// </summary>
    /// <param name="replay">The recording to play back.</param>
    /// <param name="modules">The module of an id, or null when the caller has none of it.</param>
    /// <param name="host">The services a playback needs and a replay does not record.</param>
    /// <param name="playing">
    /// The module list the caller is playing on, when it has one of its own: the replay must name those
    /// modules at those versions and no others. Null, the default, leaves the replay's own list standing,
    /// which is what a tool that loads whatever the replay names does.
    /// </param>
    /// <exception cref="ReplayRecordedElsewhereException">
    /// The replay was recorded by another engine version, or on another module list.
    /// </exception>
    /// <exception cref="WorldLoadException">The recorded inputs cannot build a world.</exception>
    /// <exception cref="ByteFormatException">
    /// The replay starts from a snapshot that does not restore into the world its modules build, which names
    /// what differs - a store, the queued commands, the random root - the way a saved world does.
    /// </exception>
    public static ReplayedRun Of(
        Replay replay,
        Func<NamespacedId, IModule?> modules,
        ReplayWorldHost host,
        IReadOnlyList<ReplayModule>? playing = null)
    {
        ArgumentNullException.ThrowIfNull(replay);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(host);

        RefuseUnlessRecordedHere(replay, playing);
        var world = TheWorldOf(replay, modules, host);
        replay.Snapshot?.RestoreInto(world);
        var commands = TheCommandsOf(replay.CommandLog.Span, out var payloads);
        return new ReplayedRun(replay, world, commands, payloads);
    }

    /// <summary>
    /// Plays the replay from where it stands up to and including <paramref name="tick"/>, or stops early at
    /// the first checkpoint that differs. The world then stands at the tick after it.
    /// </summary>
    public void PlayTo(long tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(tick, Ticks);
        PlayUpTo(tick);
    }

    /// <summary>
    /// Plays every tick the replay recorded, or stops at the first checkpoint that differs.
    /// </summary>
    public void PlayToTheEnd() => PlayUpTo(Ticks - 1);

    /// <summary>
    /// Plays this many ticks on from where the world stands, or stops early at the first checkpoint that
    /// differs. Unlike <see cref="PlayTo"/> this is not bounded by the checkpoints the replay recorded,
    /// because a run that failed between two checkpoints logged the commands of every tick it played and
    /// hashed only the checkpoints it got past: a caller re-simulating such a run asks for the ticks it ran.
    /// </summary>
    public void PlayTicks(long ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        PlayUpTo(World.Tick + ticks - 1);
    }

    // A replay means nothing on an engine or a module list it was not recorded on (design section 6), so it
    // is refused here, before a world is built and therefore before any tick runs.
    private static void RefuseUnlessRecordedHere(Replay replay, IReadOnlyList<ReplayModule>? playing)
    {
        if (replay.SimulationVersion != EngineInfo.SimulationVersion)
        {
            throw ReplayRecordedElsewhereException.OfTheEngineVersion(
                replay.SimulationVersion, EngineInfo.SimulationVersion);
        }

        if (playing is not null)
        {
            RefuseUnlessTheseModules(replay.Modules, playing);
        }
    }

    // The ids and versions on both sides, not their order: the playback's order is the replay's own, because
    // the world is built from the list the replay records.
    private static void RefuseUnlessTheseModules(
        IReadOnlyList<ReplayModule> recorded, IReadOnlyList<ReplayModule> playing)
    {
        foreach (var module in recorded)
        {
            var here = ModuleIn(playing, module.Id);
            if (here is null)
            {
                throw ReplayRecordedElsewhereException.Of(
                    TheModuleList, Text(module), $"no module '{module.Id}'");
            }

            if (here.Value.Version != module.Version)
            {
                throw ReplayRecordedElsewhereException.Of(TheModuleList, Text(module), Text(here.Value));
            }
        }

        foreach (var module in playing)
        {
            if (ModuleIn(recorded, module.Id) is null)
            {
                throw ReplayRecordedElsewhereException.Of(
                    TheModuleList, $"no module '{module.Id}'", Text(module));
            }
        }
    }

    private static ReplayModule? ModuleIn(IReadOnlyList<ReplayModule> modules, NamespacedId id)
    {
        foreach (var module in modules)
        {
            if (module.Id == id)
            {
                return module;
            }
        }

        return null;
    }

    private static string Text(ReplayModule module) => $"module '{module.Id}' version {module.Version}";

    private static World TheWorldOf(Replay replay, Func<NamespacedId, IModule?> modules, ReplayWorldHost host)
    {
        var inputs = replay.WorldInputs;
        return new WorldBuilder(TheModulesOf(replay.Modules, modules))
        {
            Seed = inputs.Seed,
            Time = host.Time,
            Log = host.Log,
            Metrics = host.Metrics,
            Profiler = host.Profiler,
            Jobs = host.Jobs,
            ChunkSize = inputs.ChunkSize,
            MaximumLiveEntityIds = inputs.MaximumLiveEntityIds,
            StartingEntityRows = inputs.StartingEntityRows,
            StartingEntityCommands = inputs.StartingEntityCommands,
            CheckpointInterval = inputs.CheckpointInterval,
            CheckInterval = host.CheckInterval,
            CommandCapacity = inputs.CommandCapacity,
            CommandPayloadByteCapacity = inputs.CommandPayloadByteCapacity,
            CommandPayloadByteLimit = inputs.CommandPayloadByteLimit,
            EventCapacity = inputs.EventCapacity,
            TimedTickCapacity = TheLatestTickAlone,
            HashTickCapacity = TheLatestHashTickAlone,
        }.Build();
    }

    // What the caller answers for each recorded module, refused where it has none of that id or one at
    // another version: a module's version is part of what the run was, as the engine version is.
    private static IModule[] TheModulesOf(
        IReadOnlyList<ReplayModule> recorded, Func<NamespacedId, IModule?> modules)
    {
        var built = new IModule[recorded.Count];
        for (var order = 0; order < recorded.Count; order++)
        {
            var module = recorded[order];
            built[order] = modules(module.Id) ?? throw ReplayRecordedElsewhereException.Of(
                TheModuleList, Text(module), $"no module '{module.Id}'");
            if (built[order].Version != module.Version)
            {
                throw ReplayRecordedElsewhereException.Of(
                    TheModuleList,
                    Text(module),
                    $"module '{module.Id}' version {built[order].Version}");
            }
        }

        return built;
    }

    // Two passes over the log: one to size the arrays, one to fill them. The payloads are copied, because a
    // record read by the log reader is a view over bytes the replay owns.
    private static LoggedCommand[] TheCommandsOf(ReadOnlySpan<byte> log, out byte[] payloads)
    {
        var sizing = new CommandLogReader(log);
        var count = 0;
        var payloadBytes = 0;
        while (sizing.TryReadNext(out var sized))
        {
            count++;
            payloadBytes += sized.Payload.Length;
        }

        var commands = new LoggedCommand[count];
        payloads = new byte[payloadBytes];
        var reading = new CommandLogReader(log);
        var order = 0;
        var written = 0;
        while (reading.TryReadNext(out var command))
        {
            command.Payload.CopyTo(payloads.AsSpan(written));
            commands[order++] = new LoggedCommand(
                command.Type,
                command.PlayerSlot,
                command.TargetTick,
                command.Sequence,
                written,
                command.Payload.Length);
            written += command.Payload.Length;
        }

        return commands;
    }

    // One past the last tick any run the replay could be of played. A checkpoint is written as a tick closes,
    // every _checkpointInterval ticks, so a run that stopped before its next checkpoint was due stopped no
    // further than that interval past the last checkpoint it took - and a run whose very first tick failed
    // took none, leaving tick 0 as the one tick to play. Nothing beyond is in the replay at all.
    private long TicksTheRecordingHolds =>
        (_checkpoints.Count == 0 ? -1 : _checkpoints[^1].Tick) + _checkpointInterval + 1;

    private void PlayUpTo(long last)
    {
        // The second line of defence behind the head of a failure bundle, which travels beside the replay
        // and so can name a tick the run it carries never played: whatever a caller asks for, a playback
        // stops at the run the replay recorded.
        if (last >= TicksTheRecordingHolds)
        {
            throw new ByteFormatException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The replay holds no tick past {TicksTheRecordingHolds - 1}: it holds "
                    + $"{_checkpoints.Count} checkpoints, the last at tick {Ticks - 1}, and checkpointed "
                    + $"every {_checkpointInterval} ticks, but playback requested tick {last}."),
                offset: 0,
                "playback tick");
        }

        while (World.Tick <= last && FirstDifference is null)
        {
            PlayOneTick();
        }
    }

    private void PlayOneTick()
    {
        var tick = World.Tick;

        // Every record up to this tick, not only the ones aimed at it: a log whose ticks run backwards is
        // refused by the world, which names the command, rather than silently skipped here.
        while (_nextCommand < _commands.Length && _commands[_nextCommand].TargetTick <= tick)
        {
            Submit(_commands[_nextCommand++]);
        }

        World.Advance();
        KeepWhatTheWorldRefused();
        Compare(tick);
    }

    // What the world refused in the tick that has just closed, read before the next tick forgets it: a
    // refusal is part of what a run was, and the recording's report holds the run's own, so a tool compares
    // the two. Past the first RejectionsKept the count goes on growing, as a run's report does.
    private void KeepWhatTheWorldRefused()
    {
        var refused = World.RejectedCommandCount;
        Rejected += refused;
        for (var index = 0; index < refused && _rejectionsKept < RejectionsKept; index++)
        {
            _rejections[_rejectionsKept++] = World.GetRejectedCommand(index);
        }
    }

    private void Submit(in LoggedCommand logged) =>
        World.Submit(new Command(
            logged.Type,
            logged.PlayerSlot,
            logged.TargetTick,
            logged.Sequence,
            _payloads.AsSpan(logged.PayloadAt, logged.PayloadLength)));

    // The hash of a checkpoint tick as a run records it: the trail's entry for the tick where the checkpoint
    // interval falls on it, and the stores as they stand for the last tick of a run that falls between two.
    private void Compare(long tick)
    {
        if (_nextCheckpoint >= _checkpoints.Count || _checkpoints[_nextCheckpoint].Tick != tick)
        {
            return;
        }

        var recorded = _checkpoints[_nextCheckpoint++];
        var played = tick % _checkpointInterval == 0 ? World.FinalStateHash() : World.StateHashNow();
        CheckpointsCompared++;
        LastPlayedHash = played;
        if (played != recorded.Hash)
        {
            FirstDifference = new ReplayDifference(tick, recorded.Hash, played);
        }
    }

    private readonly record struct LoggedCommand(
        NamespacedId Type, int PlayerSlot, long TargetTick, long Sequence, int PayloadAt, int PayloadLength);
}
