// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The replay every run records (design section 6): what a writer puts in it, what a reader gets back, and
/// that the bytes are the documented ones.
/// </summary>
public class ReplayTests
{
    private static readonly NamespacedId[] CommandTypes = [TradeModule.PostId];

    private static readonly ReplayModule[] Modules =
    [
        new(new NamespacedId("a:trade"), new ModuleVersion(1, 0, 0)),
    ];

    private static readonly string[] CommandsOfFourTicks =
    [
        "tick 1 slot 0 sequence 0 a:post",
        "tick 2 slot 0 sequence 1 a:post",
        "tick 3 slot 0 sequence 2 a:post",
        "tick 4 slot 0 sequence 3 a:post",
    ];

    private static readonly long[] CheckpointTicksOfFourTicks = [0, 2];

    private static readonly string[] CommandsOfThreeTicks = CommandsOfFourTicks[..3];

    [Test]
    public void ReadFrom_OfTheReplayOfARun_GivesBackEveryPartAsItWasRecorded()
    {
        using var host = new SnapshotHost(checkpointInterval: 2);
        var builder = host.Builder(new TradeModule());
        var world = builder.Build();
        var inputs = ReplayWorldInputs.Of(builder);

        var replay = Replayed(world, inputs, ticks: 4);

        Assert.Multiple(() =>
        {
            Assert.That(replay.Version, Is.EqualTo(ReplayWriter.Format));
            Assert.That(replay.SimulationVersion, Is.EqualTo(EngineInfo.SimulationVersion));
            Assert.That(replay.Modules, Is.EqualTo(Modules));
            Assert.That(replay.WorldInputs, Is.EqualTo(inputs));
            Assert.That(replay.WorldInputs.Seed, Is.EqualTo(world.Seed));
            Assert.That(CommandsIn(replay), Is.EqualTo(CommandsOfFourTicks));
            Assert.That(replay.Checkpoints.Select(static one => one.Tick), Is.EqualTo(CheckpointTicksOfFourTicks));
            Assert.That(replay.Checkpoints.Select(static one => one.Hash), Is.All.Not.Zero);
        });
    }

    // The log a replay carries is the log a run writes beside it, byte for byte: one reader reads both, and a
    // tool that knows the command log can be pointed at the bytes the replay holds.
    [Test]
    public void ReadFrom_OfTheReplayOfARun_CarriesTheSameBytesAsTheRunsOwnCommandLog()
    {
        using var host = new SnapshotHost();
        var builder = host.Builder(new TradeModule());
        var world = builder.Build();

        var replay = Replayed(world, ReplayWorldInputs.Of(builder), ticks: 3);

        Assert.That(replay.CommandLog.ToArray(), Is.EqualTo(LoggedBytesOf(ticks: 3)));
    }

    [Test]
    public void ReadFrom_OfAReplayOfALaterFormatVersion_IsRefusedNamingBothVersions()
    {
        var bytes = BytesOfAShortRun();
        bytes[Replays.VersionAt] = ReplayWriter.Format + 1;

        var refusal = Assert.Throws<ByteFormatException>(() => Replays.ReadFrom(bytes))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain(
                string.Create(CultureInfo.InvariantCulture, $"format version {ReplayWriter.Format + 1}")));
            Assert.That(refusal.Message, Does.Contain(
                string.Create(CultureInfo.InvariantCulture, $"reads version {ReplayWriter.Format}")));
        });
    }

    // How a later section is added without breaking this build: a chunk of a kind it does not know is
    // stepped over by its length, so only a breaking change has to raise the format version.
    [Test]
    public void ReadFrom_OfAReplayWithASectionThisBuildDoesNotKnow_ReadsEveryPartItDoesKnow()
    {
        using var host = new SnapshotHost(checkpointInterval: 2);
        var builder = host.Builder(new TradeModule());
        var world = builder.Build();
        var inputs = ReplayWorldInputs.Of(builder);
        var bytes = Recorded(world, inputs, ticks: 3);

        var read = Replays.ReadFrom(WithAnUnknownChunkBeforeTheCommandLog(bytes));

        Assert.Multiple(() =>
        {
            Assert.That(read.WorldInputs, Is.EqualTo(inputs));
            Assert.That(CommandsIn(read), Is.EqualTo(CommandsOfThreeTicks));
            Assert.That(read.Checkpoints, Is.EqualTo(Replays.ReadFrom(bytes).Checkpoints));
        });
    }

    // A checkpoint of a tick the snapshot has already run could never be compared, and a playback that
    // compares nothing has no difference to report: without this refusal such a replay reads as a pass.
    [Test]
    public void ReadFrom_OfAReplayWhoseCheckpointIsBeforeItsSnapshot_IsRefusedNamingBothTicks()
    {
        var bytes = BytesOfARunCheckpointedBeforeItsSnapshot();

        var refusal = Assert.Throws<ByteFormatException>(() => Replays.ReadFrom(bytes))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain("snapshot of tick 2"));
            Assert.That(refusal.Message, Does.Contain("first checkpoint is of tick 0"));
            Assert.That(refusal.What, Is.EqualTo("checkpoint tick"));
        });
    }

    // The bytes of a recorded run frozen in a committed file: the format a bundle, a hash comparison and
    // every tool that reads a replay is written against. CI holds Windows x64, Linux x64 and macOS ARM64 to
    // them.
    [Test]
    public void Record_OfARun_WritesTheBytesOfTheGoldenFile() =>
        Golden.Verify(Described(BytesOfAShortRun()), "Replay.Bytes");

    // The head ends where the first chunk begins, and the first chunk a run writes is the command log's
    // header, which is the only place a replay holds a command log's opening bytes.
    private static byte[] WithAnUnknownChunkBeforeTheCommandLog(byte[] replay)
    {
        var at = replay.AsSpan().IndexOf("ECMD"u8) - Replays.ChunkHeaderBytes;
        var unknown = new ByteWriter(limit: 64);
        unknown.WriteByte(200);
        unknown.WriteBlock([1, 2, 3]);
        return [.. replay[..at], .. unknown.Written, .. replay[at..]];
    }

    // A world two ticks on, recorded from the snapshot of that state but checkpointed at tick 0: a replay no
    // playback could compare.
    private static byte[] BytesOfARunCheckpointedBeforeItsSnapshot()
    {
        using var host = new SnapshotHost();
        var builder = host.Builder(new TradeModule());
        var world = builder.Build();
        world.Advance();
        world.Advance();
        using var written = new MemoryStream();
        using (var replay = new ReplayWriter(
            written,
            ReplayWorldInputs.Of(builder),
            Modules,
            CommandTypes,
            commandLogCopy: null,
            WorldSnapshot.Of(world)))
        {
            replay.Checkpoint(tick: 0, world.StateHashNow());
        }

        return written.ToArray();
    }

    private static byte[] BytesOfAShortRun()
    {
        using var host = new SnapshotHost(checkpointInterval: 2);
        var builder = host.Builder(new TradeModule());
        var world = builder.Build();
        return Recorded(world, ReplayWorldInputs.Of(builder), ticks: 3);
    }

    private static Replay Replayed(World world, ReplayWorldInputs inputs, int ticks) =>
        Replays.ReadFrom(Recorded(world, inputs, ticks));

    // A run as a host plays it: a command into the world and the replay alike, a tick, then the state hash of
    // every checkpoint tick.
    private static byte[] Recorded(World world, ReplayWorldInputs inputs, int ticks)
    {
        using var written = new MemoryStream();
        using (var replay = new ReplayWriter(written, inputs, Modules, CommandTypes, commandLogCopy: null))
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                if (tick % inputs.CheckpointInterval == 0)
                {
                    replay.Checkpoint(tick, world.StateHashNow());
                }

                var command = PostingOf(tick + 1, sequence: tick);
                world.Submit(command);
                replay.CommandLog.Record(command);
                world.Advance();
            }
        }

        return written.ToArray();
    }

    // The same commands written to a command log of their own, as a run writes one beside its replay.
    private static byte[] LoggedBytesOf(int ticks)
    {
        using var written = new MemoryStream();
        using (var log = new CommandLogWriter(
            written,
            CommandTypes,
            SnapshotHost.CommandPayloadByteLimit,
            CommandLogWriter.DefaultBufferByteCapacity))
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                log.Record(PostingOf(tick + 1, sequence: tick));
            }
        }

        return written.ToArray();
    }

    private static Command PostingOf(long targetTick, long sequence)
    {
        var payload = new ByteWriter(limit: 64);
        Posting.Write(payload, new Posting(Row: 0, Amount: targetTick));
        return new Command(TradeModule.PostId, playerSlot: 0, targetTick, sequence, payload.Written);
    }

    private static string[] CommandsIn(Replay replay)
    {
        var read = new List<string>();
        var reader = new CommandLogReader(replay.CommandLog.Span);
        while (reader.TryReadNext(out var command))
        {
            read.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"tick {command.TargetTick} slot {command.PlayerSlot} sequence {command.Sequence} "
                + $"{command.Type}"));
        }

        return [.. read];
    }

    private static string Described(byte[] bytes)
    {
        var lines = new StringBuilder();
        for (var at = 0; at < bytes.Length; at += 8)
        {
            var row = bytes.AsSpan(at, int.Min(8, bytes.Length - at));
            lines.Append(string.Create(CultureInfo.InvariantCulture, $"{at:x4}: "))
                .Append(string.Join(
                    ' ',
                    row.ToArray().Select(static one => one.ToString("x2", CultureInfo.InvariantCulture))))
                .Append('\n');
        }

        return lines.ToString();
    }
}
