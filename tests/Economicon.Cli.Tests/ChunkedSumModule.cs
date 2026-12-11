// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A test-only module whose one system splits its work into chunks, combines their partial results in chunk
/// order and writes the number that comes out into a table store of its own, so a world's state depends on
/// a parallel reduction. The combine is deliberately not commutative, so a run that combined the chunks in
/// another order - or let two threads race - reaches another number, another store hash and another trail.
/// <see cref="CombinedAfter"/> is the same fold done on one thread, which is what a scenario claims.
/// No engine file names it: a test hands it in through the catalog, as a mod's is handed in.
/// </summary>
internal sealed class ChunkedSumModule : IModule
{
    public const string Named = "summod:mod";

    /// <summary>The ID of the module's table store, whose one row holds what the chunks combined to.</summary>
    public const string Total = "summod:total";

    /// <summary>How many elements a tick's reduction runs over.</summary>
    private const int Elements = 4096;

    /// <summary>
    /// How many elements one chunk holds. Fixed, never sized by the thread count, so the chunks of a tick
    /// are the same chunks on one thread and on eight (.claude/rules/determinism.md).
    /// </summary>
    private const int ChunkSize = 64;

    /// <summary>
    /// What the fold is taken modulo, so no number in it can overflow however many chunks or ticks there
    /// are: the greatest value a step can reach is this times <see cref="Multiplier"/> plus one chunk's sum.
    /// </summary>
    private const long Modulus = 1_000_003;

    /// <summary>What the fold multiplies by, which is what makes the order of the chunks reach the result.</summary>
    private const long Multiplier = 31;

    private const int TotalColumn = 0;

    public NamespacedId Id { get; } = new(Named);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// What the store holds once <paramref name="tick"/> has closed, folded first chunk to last on one
    /// thread: the definition the parallel reduction has to agree with.
    /// </summary>
    public static long CombinedAfter(long tick)
    {
        var combined = Seeded(tick);
        for (var start = 0; start < Elements; start += ChunkSize)
        {
            combined = (combined * Multiplier + SumOf(start, int.Min(start + ChunkSize, Elements))) % Modulus;
        }

        return combined;
    }

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var total = builder.AddTableStore(new NamespacedId(Total), rowCount: 1, typeof(long));
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId("summod:combine"), SystemPhase.Update, new Combine(total))
            {
                Writes = [new NamespacedId(Total)],
            });
    }

    // Where the fold starts, which differs by tick so no two ticks leave the store the same.
    private static long Seeded(long tick) => (tick + 1) % Modulus;

    private static long SumOf(int start, int end)
    {
        var sum = 0L;
        for (var i = start; i < end; i++)
        {
            sum += i + 1;
        }

        return sum;
    }

    private sealed class Combine(TableStore total) : ISystem
    {
        // Made once and reused every tick: a reduction keeps its chunks' slots, so a tick allocates none.
        private readonly ChunkSums _sums = new();

        public void Run(in SystemContext context) =>
            total.Write<long>(TotalColumn)[0] = context.Jobs.Reduce(
                _sums, Elements, ChunkSize, Seeded(context.Tick));
    }

    // The partial of a chunk is the sum of its own elements, computed on whichever thread runs it; the fold
    // runs on the calling thread in chunk order, which is what makes the result the same on any thread count.
    private sealed class ChunkSums : ChunkReduction<long>
    {
        protected override long ReduceChunk(in Chunk chunk) => SumOf(chunk.Start, chunk.End);

        protected override long Combine(long combined, long chunkPartial) =>
            (combined * Multiplier + chunkPartial) % Modulus;
    }
}
