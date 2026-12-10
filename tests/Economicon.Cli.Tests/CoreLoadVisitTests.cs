// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The ten systems of <c>core-load</c> that each visit every entity once in parallel chunks: every entity is
/// visited exactly once by each of them, with the draw its chunk's stream gives for its place in the chunk,
/// whatever the number of threads.
/// </summary>
public class CoreLoadVisitTests
{
    // Two fill ticks, so the tick that visits removes nothing and the entities it visited are still there to
    // read. Its forty rows lie in four tables of ten, so a chunk of eight straddles a table boundary: an
    // entity skipped or visited twice at a boundary, or a draw taken out of step, leaves another level behind.
    private const int Entities = 80;
    private const int ChurnPerTick = 40;

    private const int SpawnsPerArchetype = ChurnPerTick / CoreLoadModule.Archetypes;

    /// <summary>The rows the visited tick walks: the entities the tick before it spawned.</summary>
    private const int VisitedRows = ChurnPerTick;
    private const int FieldRows = 16;
    private const int ChunkSize = 8;
    private const ulong Seed = 7;

    // The tick that visits the entities the tick before it spawned. A new world's first tick has no entity to
    // visit: a spawn is applied after the systems have run.
    private const long VisitedTick = 1;

    private static readonly Fixed64 Half = Fixed64.FromRaw(Fixed64.One.Raw / 2);

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(8)]
    public void Advance_TheTickAfterTheFirstSpawns_LeavesEveryEntityTheLevelTenVisitsOfItsChunkGiveIt(int threads)
    {
        using var host = new CoreLoadWorld(
            new CoreLoadModule(Entities, ChurnPerTick, FieldRows), threads, ChunkSize, seed: Seed);
        var world = host.World;
        world.Advance();

        world.Advance();

        Assert.That(LevelsOf(world), Is.EqualTo(ExpectedLevels()));
    }

    // The raw levels of every live entity, smallest first: the entities the visited tick walked and the ones
    // it spawned, which it spawned after the visits and so did not visit.
    private static long[] LevelsOf(World world)
    {
        var level = (Component<Fixed64>)world.GetStore(CoreLoadModule.LevelId);
        var reuses = world.Entities.ReuseCounters;
        var levels = new List<long>();
        for (var slot = 0; slot < reuses.Length; slot++)
        {
            // A live slot's reuse counter is odd: it is bumped on every allocation and every removal.
            if (reuses[slot] % 2 == 1)
            {
                levels.Add(level.Read(EntityId.Parse($"{slot}#{reuses[slot]}")).Raw);
            }
        }

        levels.Sort();
        return [.. levels];
    }

    // What the visited tick must leave, worked out from the public chunk streams alone: the ten visits over
    // the Entities rows the query walks, then the levels the tick's own spawns start with.
    private static long[] ExpectedLevels()
    {
        var levels = new Fixed64[VisitedRows];
        for (var row = 0; row < levels.Length; row++)
        {
            // Every table holds ten entities whose starting levels are the raw counts 0 to 9 in row order, so
            // the row's starting level is its place within its table whichever table the query reaches first.
            levels[row] = Fixed64.FromRaw(row % SpawnsPerArchetype);
        }

        for (var visit = 0; visit < CoreLoadModule.VisitSystems; visit++)
        {
            Visit(levels, CoreLoadModule.VisitId(visit));
        }

        var expected = new List<long>();
        foreach (var level in levels)
        {
            expected.Add(level.Raw);
        }

        for (var archetype = 0; archetype < CoreLoadModule.Archetypes; archetype++)
        {
            for (var spawn = 0; spawn < SpawnsPerArchetype; spawn++)
            {
                expected.Add(VisitedTick + spawn);
            }
        }

        expected.Sort();
        return [.. expected];
    }

    // What one visit leaves in a level: half of what it held and the draw, which keeps a level under two
    // however many visits it takes.
    private static Fixed64 Visited(Fixed64 level, Fixed64 drawn) => (level * Half) + drawn;

    // One visit system's pass over the rows: chunk by chunk, each row taking the next draw of its chunk's own
    // stream, which is what the system's chunks see however the threads share them out.
    private static void Visit(Fixed64[] levels, NamespacedId system)
    {
        for (var start = 0; start < levels.Length; start += ChunkSize)
        {
            var draws = RandomSource.ForChunk(new WorldSeed(Seed), system, start / ChunkSize, VisitedTick);
            var end = start + ChunkSize < levels.Length ? start + ChunkSize : levels.Length;
            for (var row = start; row < end; row++)
            {
                levels[row] = Visited(levels[row], draws.NextFraction());
            }
        }
    }
}
