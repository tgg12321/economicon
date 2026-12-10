// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using NUnit.Framework;
using static Economicon.Sim.Tests.Herding;

namespace Economicon.Sim.Tests;

/// <summary>
/// Where a system may record its spawns and removals once it splits its work across threads: on its own
/// thread, before or after a parallel call, and never from inside one of the call's chunks. A chunk's commands
/// would be recorded in whatever order the threads ran, so a chunk that records fails, the same way with any
/// number of threads, and the commands the world applies are the same on every machine
/// (work/m1-jobs/progress.md, the merge of m1-entities).
/// </summary>
public class EntityCommandThreadTests
{
    private const int Elements = 64;
    private const int ChunkSize = 4;
    private const int Spawned = 5;

    [TestCase(1)]
    [TestCase(8)]
    public void Spawn_FromInsideAChunk_FailsSayingToRecordOnTheSystemsOwnThread(int threads)
    {
        using var host = new WorldHost(threads: threads, chunkSize: ChunkSize);
        var herd = new HerdModule();
        var world = host.Build([herd, new SystemsModule("b:sower", [Declared("b:sow", SystemPhase.Update,
            (in SystemContext context) => context.Jobs.Run(
                new Recording(context, chunkRecorder => chunkRecorder.Spawn(herd.Trees)), Elements, ChunkSize))])]);

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'b:sow'").And.Contain("inside a chunk").And.Contain("tick 0"));
    }

    [TestCase(1)]
    [TestCase(8)]
    public void Remove_FromInsideAChunk_FailsSayingToRecordOnTheSystemsOwnThread(int threads)
    {
        using var host = new WorldHost(threads: threads, chunkSize: ChunkSize);
        var herd = new HerdModule();
        EntityId[] trees = [];
        var world = host.Build([herd, new SystemsModule("b:feller", [Declared("b:fell", SystemPhase.Update,
            (in SystemContext context) => context.Jobs.Run(
                new Recording(context, chunkRecorder => chunkRecorder.Remove(trees[0])), Elements, ChunkSize))])]);
        trees = SpawnTrees(world, herd, 1, 2);

        var failure = Assert.Throws<InvalidOperationException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'b:fell'").And.Contain("inside a chunk"));
    }

    // The parallel call is over once it returns: the system's own thread records as it did before the call,
    // and the tick applies what it recorded, with 1 thread and with 8.
    [TestCase(1)]
    [TestCase(8)]
    public void Spawn_OnTheSystemsOwnThreadAfterAParallelCall_IsApplied(int threads)
    {
        using var host = new WorldHost(threads: threads, chunkSize: ChunkSize);
        var herd = new HerdModule();
        var world = host.Build([herd, new SystemsModule("b:sower", [Declared("b:sow", SystemPhase.Update,
            (in SystemContext context) =>
            {
                context.Jobs.Run(new Recording(context, _ => { }), Elements, ChunkSize);
                for (var tree = 0; tree < Spawned; tree++)
                {
                    context.Spawn(herd.Trees).Set(herd.Age, tree);
                }
            })])]);

        world.Advance();

        Assert.That(world.Entities.LiveCount, Is.EqualTo(Spawned));
    }

    // A job that does to the system's context, in every chunk, what the test says.
    private sealed class Recording(SystemContext context, Action<SystemContext> inEachChunk) : ChunkJob
    {
        public override void RunChunk(in Chunk chunk) => inEachChunk(context);
    }
}
