// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What recording a replay costs a run: a tick's commands and its checkpoint go into the stream as the tick
/// produces them, allocating nothing, so a run of any length records its replay without a hitch.
/// </summary>
// Allocation.Measure counts one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class ReplayWriterCostTests
{
    private const int WarmUpRuns = 100;
    private const int MeasuredRuns = 1_000;

    // A tick of a four-slot scenario: one command from each slot, then the tick's checkpoint.
    private const int CommandsPerTick = 4;

    private static readonly ReplayModule[] Modules =
    [
        new(new NamespacedId("a:trade"), new ModuleVersion(1, 0, 0)),
    ];

    [Test]
    public void Record_OfATicksCommandsAndItsCheckpointAfterWarmUp_AllocatesNothing()
    {
        var stream = new CountedBytes();
        using var writer = new ReplayWriter(stream, Inputs, Modules, Logs.Types, commandLogCopy: null);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, run => RecordATick(writer, tick: run));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // The measured ticks did reach the stream, the command log's flushes among them.
            Assert.That(stream.WriteCount, Is.GreaterThan(WarmUpRuns + MeasuredRuns));
            Assert.That(
                writer.RecordedCommandCount,
                Is.EqualTo((WarmUpRuns + MeasuredRuns) * CommandsPerTick));
            Assert.That(writer.CheckpointCount, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        });
    }

    private static ReplayWorldInputs Inputs =>
        new()
        {
            Seed = new WorldSeed(20_261_212),
            ChunkSize = 16,
            MaximumLiveEntityIds = 32,
            StartingEntityRows = 16,
            StartingEntityCommands = 16,
            CheckpointInterval = 1,
            CommandCapacity = 32,
            CommandPayloadByteCapacity = 1024,
            CommandPayloadByteLimit = Logs.PayloadByteLimit,
            EventCapacity = 64,
            DefCount = 0,
        };

    private static void RecordATick(ReplayWriter writer, long tick)
    {
        for (var slot = 0; slot < CommandsPerTick; slot++)
        {
            writer.CommandLog.Record(
                new Command(Logs.Types[0], slot, tick, sequence: tick, Logs.Payload));
        }

        writer.Checkpoint(tick, hash: (ulong)tick);
    }
}
