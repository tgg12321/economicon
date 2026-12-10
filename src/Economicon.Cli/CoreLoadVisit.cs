// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// One of the ten systems of <c>core-load</c> that each visit every entity once a tick, in parallel chunks of
/// the size the world's host chose: every row takes the next draw of its chunk's own stream and one
/// fixed-point multiply and add. The chunks run over the query's rows as one run, so a chunk falls where the
/// element count and the chunk size put it and never on a table boundary, and no two chunks of the tick share
/// a stream.
/// </summary>
internal sealed class CoreLoadVisit(CoreLoad load) : ISystem
{
    private readonly VisitChunks _chunks = new(load);

    public void Run(in SystemContext context)
    {
        _chunks.Context = context;
        context.Jobs.Run(_chunks, load.LiveRows(), context.ChunkSize);
    }

    private sealed class VisitChunks(CoreLoad load) : ChunkJob
    {
        public SystemContext Context { get; set; }

        public override void RunChunk(in Chunk chunk)
        {
            var draws = Context.ChunkStream(chunk);
            var reached = 0;
            foreach (var table in load.Every)
            {
                reached += Visit(table, in chunk, reached, ref draws);
                if (reached >= chunk.End)
                {
                    return;
                }
            }
        }

        // Visits the rows of one table that fall in the chunk, given that reached rows of the query lie
        // before it, and gives back the rows the table holds so the walk goes on past it.
        private int Visit(EntityRows table, in Chunk chunk, int reached, ref RandomSource draws)
        {
            var rows = table.Ids.Length;
            if (reached + rows <= chunk.Start)
            {
                return rows;
            }

            var from = chunk.Start > reached ? chunk.Start - reached : 0;
            var until = chunk.End - reached < rows ? chunk.End - reached : rows;

            // Taken in the chunk: a span cannot wait in a field for the threads that run the chunks.
            var levels = load.Level.Write(table);
            for (var row = from; row < until; row++)
            {
                levels[row] = CoreLoad.Visited(levels[row], draws.NextFraction());
            }

            return rows;
        }
    }
}
