// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;

namespace Economicon.Sim;

/// <summary>
/// The field pass of <c>core-load</c>: the system that writes every row of the world's table store from
/// parallel chunks, each row taking the next draw of its chunk's own stream, and then folds those rows into
/// one number with an ordered reduction whose combine depends on the place of every chunk. The fold is what a
/// partial combined out of its chunk's place would change, so it is what the thread-count sweep holds the
/// scheduler to.
/// </summary>
internal sealed class CoreLoadFold : ISystem
{
    /// <summary>The one column of each of the pass's two stores.</summary>
    internal const int Column = 0;

    // Worked out where it is read and never held in a static field, as Fixed64.One itself is: a simulation
    // assembly keeps all state in a World (the determinism rule, pinned by SimStaticStateTests). The whole
    // expression is constants, so it costs the field pass nothing.
    private static Fixed64 Half => Fixed64.FromRaw(Fixed64.One.Raw / 2);

    private readonly TableStore _field;
    private readonly TableStore _total;
    private readonly FieldChunks _chunks;
    private readonly FieldSums _sums;

    internal CoreLoadFold(ModuleBuilder builder, int fieldRows)
    {
        _field = builder.AddTableStore(CoreLoadModule.FieldId, fieldRows, typeof(Fixed64));
        _total = builder.AddTableStore(CoreLoadModule.TotalId, rowCount: 1, typeof(Fixed64));
        _chunks = new FieldChunks(_field);
        _sums = new FieldSums(_field);
    }

    /// <summary>
    /// The store the pass writes and folds, for the invariants the module registers over its rows
    /// (<see cref="CoreLoadFieldBound"/>): the pass makes it, so this is where a rule about it reaches it.
    /// </summary>
    internal TableStore Field => _field;

    public void Run(in SystemContext context)
    {
        _chunks.Context = context;
        context.Jobs.Run(_chunks, _field.RowCount, context.ChunkSize);
        _total.Write<Fixed64>(Column)[0] =
            context.Jobs.Reduce(_sums, _field.RowCount, context.ChunkSize, Fixed64.Zero);
    }

    private sealed class FieldChunks(TableStore field) : ChunkJob
    {
        public SystemContext Context { get; set; }

        public override void RunChunk(in Chunk chunk)
        {
            var draws = Context.ChunkStream(chunk);

            // Taken in the chunk: a span cannot wait in a field for the threads that run the chunks.
            var rows = field.Write<Fixed64>(Column);
            for (var row = chunk.Start; row < chunk.End; row++)
            {
                rows[row] = (rows[row] * Half) + draws.NextFraction();
            }
        }
    }

    private sealed class FieldSums(TableStore field) : ChunkReduction<Fixed64>
    {
        // Neither associative nor commutative: what the chunks before left grows by a sixty-fourth before this
        // chunk's sum is added, so every chunk weighs differently in the total and any two partials folded the
        // other way round give another one. Growing and not shrinking: a combine that halved would forget all
        // but its last thirty-odd chunks, and a fold that misplaced an early one would pass. A row stays under
        // two, so the scenario's 64 chunks of 1,024 rows fold to under 10,000.
        private static Fixed64 Growth => Fixed64.One + Fixed64.FromRaw(Fixed64.One.Raw / 64);

        protected override Fixed64 ReduceChunk(in Chunk chunk)
        {
            var rows = field.Read<Fixed64>(Column);
            var sum = Fixed64.Zero;
            for (var row = chunk.Start; row < chunk.End; row++)
            {
                sum += rows[row];
            }

            return sum;
        }

        protected override Fixed64 Combine(Fixed64 combined, Fixed64 chunkPartial) =>
            (combined * Growth) + chunkPartial;
    }
}
