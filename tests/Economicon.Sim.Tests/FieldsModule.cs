// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module whose two systems do their work on the scheduler their world hands them: one writes every row of
/// a table store from a parallel loop, with a draw from each chunk's own stream and fixed-point arithmetic,
/// and one folds that store into a second one with an ordered reduction whose combine depends on the place
/// of every chunk.
/// What a world's hash trail must hold the same on any number of threads.
/// </summary>
internal sealed class FieldsModule(int rows) : IModule
{
    /// <summary>The one column of each of the module's stores.</summary>
    internal const int Column = 0;

    /// <summary>The store the parallel loop writes: one level a row.</summary>
    internal static readonly NamespacedId Levels = new("fields:levels");

    /// <summary>The store of one row the reduction's result is written to.</summary>
    internal static readonly NamespacedId Total = new("fields:total");

    internal static readonly NamespacedId SettleSystem = new("fields:settle");

    private static readonly Fixed64 Half = Fixed64.One / (Fixed64.One + Fixed64.One);
    private static readonly Fixed64 Growth = Fixed64.One + Fixed64.FromRaw(Fixed64.One.Raw / 64);

    public NamespacedId Id { get; } = new("fields:mod");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var levels = builder.AddTableStore(Levels, rows, typeof(Fixed64));
        var total = builder.AddTableStore(Total, rowCount: 1, typeof(Fixed64));
        builder.AddSystem(new SystemDeclaration(SettleSystem, SystemPhase.Update, new Settling(levels))
        {
            Writes = [Levels],
        });
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId("fields:sum"), SystemPhase.PostUpdate, new Summing(levels, total))
            {
                Reads = [Levels],
                Writes = [Total],
            });
    }

    /// <summary>
    /// What the settle system leaves in a row that held <paramref name="level"/>, given the next draw of the
    /// row's chunk: half of what it held and the draw. A level so stays under two however long the run.
    /// </summary>
    internal static Fixed64 Settled(Fixed64 level, Fixed64 drawn) => (level * Half) + drawn;

    private sealed class Settling(TableStore levels) : ISystem
    {
        private readonly SettledChunks _chunks = new(levels);

        public void Run(in SystemContext context)
        {
            _chunks.Context = context;
            context.Jobs.Run(_chunks, levels.RowCount, context.ChunkSize);
        }
    }

    private sealed class SettledChunks(TableStore levels) : ChunkJob
    {
        public SystemContext Context { get; set; }

        public override void RunChunk(in Chunk chunk)
        {
            var draws = Context.ChunkStream(chunk);

            // Taken in the chunk: a span cannot wait in a field for the threads that run the chunks.
            var values = levels.Write<Fixed64>(Column);
            for (var row = chunk.Start; row < chunk.End; row++)
            {
                values[row] = Settled(values[row], draws.NextFraction());
            }
        }
    }

    private sealed class Summing(TableStore levels, TableStore total) : ISystem
    {
        private readonly ChunkSums _sums = new(levels);

        public void Run(in SystemContext context) =>
            total.Write<Fixed64>(Column)[0] =
                context.Jobs.Reduce(_sums, levels.RowCount, context.ChunkSize, Fixed64.Zero);
    }

    private sealed class ChunkSums(TableStore levels) : ChunkReduction<Fixed64>
    {
        protected override Fixed64 ReduceChunk(in Chunk chunk)
        {
            var values = levels.Read<Fixed64>(Column);
            var sum = Fixed64.Zero;
            for (var row = chunk.Start; row < chunk.End; row++)
            {
                sum += values[row];
            }

            return sum;
        }

        // Neither associative nor commutative: what the chunks before left grows by a sixty-fourth before
        // this chunk's sum is added, so every chunk weighs differently in the total and any two partials
        // folded the other way round give another one. Growing and not shrinking: a combine that halved
        // would forget all but its last thirty-odd chunks, and a fold that misplaced an early one would
        // pass (work/m1-jobs/progress.md, T8). Under 100,000 for the 157 chunks the sweep folds.
        protected override Fixed64 Combine(Fixed64 combined, Fixed64 chunkPartial) =>
            (combined * Growth) + chunkPartial;
    }
}
