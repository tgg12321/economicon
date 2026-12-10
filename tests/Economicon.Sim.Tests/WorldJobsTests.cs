// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A system splits its work across threads with what its world hands it in the context: the job scheduler
/// and the chunk size the world's host handed the world, and a random stream for each chunk (design section
/// 4.5). Nothing of it is a static or a constant of the engine's.
/// </summary>
public class WorldJobsTests
{
    private const int Rows = 10;
    private const int ChunkSize = 4;

    // The chunks of ten rows four at a time, the last one the two left over.
    private static readonly int[] ChunkStarts = [0, 4, 8];

    [Test]
    public void Advance_WithASystem_HandsItTheSchedulerAndTheChunkSizeTheHostHandedTheWorld()
    {
        using var host = new WorldHost(threads: 2, chunkSize: ChunkSize);
        var seen = new SeenBySystem();
        var world = host.Build([ModuleOf(seen)]);

        world.Advance();

        Assert.That(seen.Jobs, Is.SameAs(host.Jobs));
        Assert.That(seen.ChunkSize, Is.EqualTo(ChunkSize));
    }

    [Test]
    public void Build_WithAChunkSize_GivesAWorldThatSaysIt()
    {
        using var host = new WorldHost(chunkSize: ChunkSize);

        var world = host.Build([]);

        Assert.That(world.ChunkSize, Is.EqualTo(ChunkSize));
    }

    [TestCase(0)]
    [TestCase(-4)]
    public void Build_WithAChunkSizeUnderOne_FailsNamingTheChunkSize(int chunkSize)
    {
        using var host = new WorldHost(chunkSize: chunkSize);

        var failure = Assert.Throws<WorldLoadException>(() => host.Build([]));

        Assert.That(failure.Message, Does.Contain("chunk size").And.Contain(chunkSize.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// The stream the context gives a chunk is the one keyed by the world's seed, the system's own ID, the
    /// chunk's index and the tick, and nothing else: not the thread that runs the chunk, and not another
    /// system's stream. Read at the second tick, so a context that kept the first tick's key would show.
    /// </summary>
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(8)]
    public void Advance_WithASystemThatDrawsInItsChunks_HandsEachChunkTheStreamOfThatSystemChunkAndTick(int threads)
    {
        using var host = new WorldHost(seed: 11, threads: threads, chunkSize: ChunkSize);
        var world = host.Build([new FieldsModule(Rows)]);

        world.Advance();
        world.Advance();

        var levels = (TableStore)world.GetStore(FieldsModule.Levels);
        Assert.That(
            levels.Read<Fixed64>(FieldsModule.Column).ToArray(), Is.EqualTo(LevelsSettledByHand(host.Seed, ticks: 2)));
    }

    // The levels one thread leaves with no scheduler and no context: each chunk's rows settled with the draws
    // of the stream keyed by the seed, the settle system's ID, that chunk and that tick.
    private static Fixed64[] LevelsSettledByHand(WorldSeed seed, int ticks)
    {
        var levels = new Fixed64[Rows];
        for (var tick = 0; tick < ticks; tick++)
        {
            for (var chunk = 0; chunk < ChunkStarts.Length; chunk++)
            {
                var draws = RandomSource.ForChunk(seed, FieldsModule.SettleSystem, chunk, tick);
                for (var row = ChunkStarts[chunk]; row < int.Min(Rows, ChunkStarts[chunk] + ChunkSize); row++)
                {
                    levels[row] = FieldsModule.Settled(levels[row], draws.NextFraction());
                }
            }
        }

        return levels;
    }

    private static SystemsModule ModuleOf(ISystem system) =>
        new("a:mod", [new SystemDeclaration(new NamespacedId("a:one"), SystemPhase.Update, system)]);

    private sealed class SeenBySystem : ISystem
    {
        internal JobScheduler? Jobs { get; private set; }

        internal int ChunkSize { get; private set; }

        public void Run(in SystemContext context)
        {
            Jobs = context.Jobs;
            ChunkSize = context.ChunkSize;
        }
    }
}
