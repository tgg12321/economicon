// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A run as a host plays and records it, for the tests that play one back: a tick's commands into the world
/// and into the log alike, the tick, then the hash of every checkpoint tick, which is the rule
/// <c>econ run</c> records a replay by.
/// </summary>
internal static class RecordedRuns
{
    /// <summary>How often these runs checkpoint: often enough that a short run has several.</summary>
    internal const int CheckpointInterval = 2;

    /// <summary>Every command is recorded as it was played, so a playback reaches every recorded hash.</summary>
    internal const long NoCommandChanged = -1;

    /// <summary>Every command of the run is one its action accepts.</summary>
    internal const long NoCommandRefused = -1;

    /// <summary>The module these runs are played by, which a playback must be given under this id.</summary>
    internal static readonly NamespacedId TradeId = new("a:trade");

    private const int Row = 0;
    private const int Slot = 0;

    // Enough to tell one tick's posting from another's wherever the log says it belongs.
    private const long AChangedAmount = 100;

    private static readonly NamespacedId[] CommandTypes = [TradeModule.PostId];
    private static readonly ReplayModule[] Modules = [new(TradeId, new ModuleVersion(1, 0, 0))];

    // The ledger is left to the module's command, so what a command posted is in the tick's state hash.
    internal static IModule? TheTradeModule(NamespacedId id) =>
        id == TradeId ? new TradeModule(leavesTheLedgerToCommands: true)
        : id == ExtraStoreModule.ExtraId ? new ExtraStoreModule()
        : null;

    // The module list a recording names, which a playback builds its world of: a run recorded beside another
    // module names it too, so the playback holds that module's stores as well.
    private static ReplayModule[] ModulesWith(IModule? beside) =>
        beside is null ? Modules : [.. Modules, new ReplayModule(beside.Id, beside.Version)];

    /// <summary>The host services a playback is given, which are the test host's own.</summary>
    internal static ReplayWorldHost HostOf(SnapshotHost host) =>
        new()
        {
            Time = host.Time,
            Log = host.Log,
            Metrics = host.Metrics,
            Profiler = host.Profiler,
            Jobs = host.Jobs,
        };

    /// <summary>
    /// Records <paramref name="ticks"/> ticks of a run on <paramref name="threads"/> tick workers, logging
    /// the command of tick <paramref name="changedAt"/> with another amount than the world was given, and
    /// posting the command of every tick from <paramref name="refusedFrom"/> on to a row the ledger has not,
    /// which the module's own validation refuses, and posting another amount from tick
    /// <paramref name="postedDifferentlyFrom"/> on, into the world and into the log alike: a recording that
    /// still plays back faithfully and whose state differs from a run without it.
    /// </summary>
    internal static Replay ReplayOf(
        int ticks,
        int threads = 1,
        long changedAt = NoCommandChanged,
        long refusedFrom = NoCommandRefused,
        long postedDifferentlyFrom = NoCommandChanged,
        IModule? beside = null,
        ContentFingerprint? content = null) =>
        Replays.ReadFrom(
            BytesOf(ticks, threads, changedAt, refusedFrom, postedDifferentlyFrom, beside, content));

    /// <summary>
    /// The same recording as its bytes, for a test that changes what the replay says of itself - the engine
    /// version, say - before reading it back.
    /// </summary>
    internal static byte[] BytesOf(
        int ticks,
        int threads = 1,
        long changedAt = NoCommandChanged,
        long refusedFrom = NoCommandRefused,
        long postedDifferentlyFrom = NoCommandChanged,
        IModule? beside = null,
        ContentFingerprint? content = null)
    {
        using var host = new SnapshotHost(threads, CheckpointInterval);
        var trade = new TradeModule(leavesTheLedgerToCommands: true);
        var builder = beside is null ? host.Builder(trade) : host.Builder(trade, beside);
        var world = builder.Build();
        var inputs = ReplayWorldInputs.Of(builder);
        using var written = new MemoryStream();
        using (var replay = new ReplayWriter(
            written, inputs, ModulesWith(beside), CommandTypes, commandLogCopy: null, content: content))
        {
            Recorded(replay, world, from: 0, to: ticks, changedAt, refusedFrom, postedDifferentlyFrom);
        }

        return written.ToArray();
    }

    /// <summary>
    /// Records a run whose start is a snapshot and not the world's seed: the world runs to tick
    /// <paramref name="from"/>, a snapshot is taken there, and the ticks from there up to
    /// <paramref name="to"/> are recorded over it. <paramref name="beside"/> is a module the recorded world
    /// is built with and the replay does not name, for a snapshot that cannot restore into the world the
    /// replay's own modules build, and <paramref name="postedDifferentlyFrom"/> posts another amount from
    /// that tick on, as a seed-start recording does.
    /// </summary>
    internal static Replay SnapshotStartReplayOf(
        int from,
        int to,
        int threads = 1,
        long postedDifferentlyFrom = NoCommandChanged,
        IModule? beside = null) =>
        Replays.ReadFrom(SnapshotStartBytesOf(from, to, threads, postedDifferentlyFrom, beside));

    /// <summary>The same recording as its bytes, for a test that reads the snapshot section itself.</summary>
    internal static byte[] SnapshotStartBytesOf(
        int from,
        int to,
        int threads = 1,
        long postedDifferentlyFrom = NoCommandChanged,
        IModule? beside = null)
    {
        using var host = new SnapshotHost(threads, CheckpointInterval);
        var trade = new TradeModule(leavesTheLedgerToCommands: true);
        var builder = beside is null ? host.Builder(trade) : host.Builder(trade, beside);
        var world = builder.Build();
        var inputs = ReplayWorldInputs.Of(builder);
        Ran(world, to: from);
        using var written = new MemoryStream();
        using (var replay = new ReplayWriter(
            written, inputs, Modules, CommandTypes, commandLogCopy: null, WorldSnapshot.Of(world)))
        {
            Recorded(replay, world, from, to, NoCommandChanged, NoCommandRefused, postedDifferentlyFrom);
        }

        return written.ToArray();
    }

    // The ticks before a snapshot start, which the replay does not record: its start is the state they left.
    private static void Ran(World world, int to)
    {
        for (var tick = 0; tick < to; tick++)
        {
            world.Submit(TradeModule.PostId, Slot, tick, tick, new Posting(Row, tick + 1), Posting.Write);
            world.Advance();
        }
    }

    private static void Recorded(
        ReplayWriter replay,
        World world,
        long from,
        long to,
        long changedAt,
        long refusedFrom,
        long postedDifferentlyFrom)
    {
        for (var tick = from; tick < to; tick++)
        {
            var refused = refusedFrom != NoCommandRefused && tick >= refusedFrom;
            var row = refused ? TradeModule.LedgerRows : Row;

            // From this tick on the ledger holds another number than the plain run's, and holds it in every
            // tick after it too: a difference that heals would leave the trails agreeing again.
            var differently = postedDifferentlyFrom != NoCommandChanged && tick >= postedDifferentlyFrom;
            var amount = differently ? tick + 1 + AChangedAmount : tick + 1;
            world.Submit(TradeModule.PostId, Slot, tick, tick, new Posting(row, amount), Posting.Write);
            replay.CommandLog.Record(
                tick == changedAt
                    ? PostingOf(tick, sequence: tick, amount: tick + 1 + AChangedAmount)
                    : world.GetQueuedCommand(world.QueuedCommandCount - 1));
            world.Advance();
            Checkpointed(replay, world, tick, to);
        }
    }

    private static void Checkpointed(ReplayWriter replay, World world, long tick, long ticks)
    {
        if (tick % CheckpointInterval == 0)
        {
            replay.Checkpoint(tick, world.FinalStateHash());
        }
        else if (tick == ticks - 1)
        {
            replay.Checkpoint(tick, world.StateHashNow());
        }
    }

    private static Command PostingOf(long targetTick, long sequence, long amount)
    {
        var payload = new ByteWriter(limit: SnapshotHost.CommandPayloadByteLimit);
        Posting.Write(payload, new Posting(Row, amount));
        return new Command(TradeModule.PostId, Slot, targetTick, sequence, payload.Written);
    }
}
