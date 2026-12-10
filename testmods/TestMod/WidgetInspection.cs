// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;

namespace TestMod;

/// <summary>
/// What the stand-in mod does with the engine's job scheduler: a system that each tick inspects its widgets
/// a bench at a time, as an ordered reduction with a combine of its own. Everything it splits the work with
/// comes from the context its world hands it: the scheduler, the size of a bench (the world's chunk size)
/// and each bench's own <see cref="RandomSource"/>, keyed by the mod's own system ID. A bench is a chunk: it
/// grades its widgets from its stream and counts the ones it rejects; the benches' counts are then stamped
/// into one tally in bench order, which the system writes to the mod's store. It reaches all of it through
/// the public API of Economicon.Core and Economicon.Sim alone, as a mod reaches them, and its tally is the
/// same on any number of threads. <see cref="InspectionModule"/> is what puts it in a world.
/// </summary>
/// <remarks>
/// Test data for a stand-in mod, not a reject rate or a tally rule anyone approved: no number here is one
/// a game or a mod would tune (work/m1-jobs/goal.md, <c>Moddability</c>).
/// </remarks>
public sealed class WidgetInspection : ISystem
{
    // A widget's grade is one of a hundred, and the ones below the mark are rejected.
    private const long Grades = 100;
    private const long RejectedBelow = 7;

    // How many bits the tally so far is turned before a bench's count is stamped into it.
    private const int TallyTurn = 5;

    private readonly Benches _benches = new();
    private readonly TableStore _tally;
    private readonly int _widgets;

    /// <summary>
    /// An inspection of <paramref name="widgets"/> widgets a tick that leaves its tally in the first row of
    /// <paramref name="tally"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">An inspection of no widgets.</exception>
    public WidgetInspection(int widgets, TableStore tally)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widgets);
        ArgumentNullException.ThrowIfNull(tally);

        _widgets = widgets;
        _tally = tally;
    }

    /// <summary>Inspects the tick's widgets and writes the tally the last bench leaves.</summary>
    public void Run(in SystemContext context)
    {
        _benches.Context = context;
        var tally = context.Jobs.Reduce(_benches, _widgets, context.ChunkSize, initial: 0L);
        _tally.Write<long>(InspectionModule.TallyColumn)[0] = tally;
    }

    // The mod's reduction, made once and reused every tick.
    private sealed class Benches : ChunkReduction<long>
    {
        // The tick's context, kept for the benches: a plain value, so keeping it allocates nothing.
        public SystemContext Context { get; set; }

        protected override long ReduceChunk(in Chunk chunk)
        {
            // The bench's own stream: the chunk's index is its key, so a bench grades the same widgets the
            // same way whichever thread it runs on.
            var grades = Context.ChunkStream(chunk);
            var rejected = 0L;
            for (var widget = chunk.Start; widget < chunk.End; widget++)
            {
                if (grades.NextLong(0, Grades) < RejectedBelow)
                {
                    rejected++;
                }
            }

            return rejected;
        }

        // The mod's own combine, and one that depends on the place of every bench: the tally so far is
        // turned before the bench's count is stamped into it, so no bench's count is ever lost from it and
        // two benches folded the other way round leave another tally.
        protected override long Combine(long combined, long chunkPartial) =>
            long.RotateLeft(combined, TallyTurn) ^ chunkPartial;
    }
}
