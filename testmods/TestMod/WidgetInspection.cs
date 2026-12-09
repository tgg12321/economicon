// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;

namespace TestMod;

/// <summary>
/// What the stand-in mod does with the engine's job scheduler: each tick it inspects its widgets a bench at
/// a time, on the scheduler it is handed, as an ordered reduction with a combine of its own. A bench is a
/// chunk: it grades its widgets from the chunk's own <see cref="RandomSource"/>, keyed by the mod's own
/// system ID, and counts the ones it rejects; the benches' counts are then carried bench to bench in bench
/// order. It reaches the scheduler, the reduction and the streams through Economicon.Core's public API alone,
/// as a mod reaches them, and its result is the same on any number of threads.
/// </summary>
/// <remarks>
/// Test data for a stand-in mod, not a reject rate or a backlog rule anyone approved: no number here is one
/// a game or a mod would tune (work/m1-jobs/goal.md, <c>Moddability</c>).
/// </remarks>
public sealed class WidgetInspection
{
    // A widget's grade is one of a hundred, and the ones below the mark are rejected.
    private const long Grades = 100;
    private const long RejectedBelow = 7;

    // A bench takes over one widget in this many of the backlog the benches before it left.
    private const long CarriedShare = 2;

    private readonly JobScheduler _scheduler;
    private readonly Benches _benches;
    private readonly int _widgets;
    private readonly int _widgetsPerBench;

    /// <summary>
    /// A mod inspecting <paramref name="widgets"/> widgets a tick in the world seeded
    /// <paramref name="seed"/>, <paramref name="widgetsPerBench"/> to a bench. The scheduler and the bench
    /// size are handed in by whoever builds the world, as an engine system's are.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">An inspection of no widgets, or of benches of none.</exception>
    public WidgetInspection(WorldSeed seed, JobScheduler scheduler, int widgets, int widgetsPerBench)
    {
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widgets);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widgetsPerBench);

        _scheduler = scheduler;
        _benches = new Benches(seed);
        _widgets = widgets;
        _widgetsPerBench = widgetsPerBench;
    }

    /// <summary>
    /// The mod's own ID for the system that inspects, in the mod's own pack: the ID that keys its benches'
    /// streams, so a draw of this system is a draw no engine system makes.
    /// </summary>
    public static NamespacedId Inspector { get; } = new("testmod:inspection");

    /// <summary>
    /// Inspects the tick's widgets and answers the backlog of rejects the last bench is left with.
    /// </summary>
    /// <exception cref="OverflowException">
    /// The backlog is outside the range a <see cref="long"/> holds, which no count of widgets an
    /// <see cref="int"/> holds can reach.
    /// </exception>
    public long Inspect(long tick)
    {
        _benches.Tick = tick;
        return _scheduler.Reduce(_benches, _widgets, _widgetsPerBench, initial: 0L);
    }

    // The mod's reduction, made once and reused every tick.
    private sealed class Benches(WorldSeed seed) : ChunkReduction<long>
    {
        public long Tick { get; set; }

        protected override long ReduceChunk(in Chunk chunk)
        {
            // The bench's own stream: the chunk's index is its key, so a bench grades the same widgets the
            // same way whichever thread it runs on.
            var grades = RandomSource.ForChunk(seed, Inspector, chunk.Index, Tick);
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

        // The mod's own combine, and one that depends on the order: a bench takes over half of what the
        // benches before it left, rounded down, and adds its own rejects.
        protected override long Combine(long combined, long chunkPartial) =>
            DMath.Add(combined / CarriedShare, chunkPartial);
    }
}
