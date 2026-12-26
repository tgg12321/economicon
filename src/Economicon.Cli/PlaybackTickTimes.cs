// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;

namespace Economicon.Cli;

/// <summary>
/// What each tick of a playback's jump took, read from outside the playback: a thread of its own watches the
/// tick the playback publishes and times the interval between two of them
/// (<c>Economicon.Persistence.ReplayScrub.Tick</c>). A jump runs on the playback's own thread and plays a
/// tick at a time without reporting what one took, so this is how a scene measures the playback's tick times
/// while a frame thread draws its progress beside it (work/m5-replay-scrubber/plan.json, T8).
/// </summary>
/// <remarks>
/// <para>
/// Each reading is one whole tick of the playback - the commands of that tick read and applied, the world
/// advanced, the recording's checkpoint compared - plus the handover of the gate the playback takes per tick
/// (<c>ReplayScrub.TheGateIsHandedOver</c>), which is part of what a jump costs a tick while a host reads the
/// world beside it. Nothing of the frame path is in it.
/// </para>
/// <para>
/// The watch yields rather than spinning hot, so a worker of the playback's own pool always wins a core over
/// it; the cost of that is a tick it notices late, which it counts (<see cref="TicksMissed"/>) rather than
/// timing as two. A pass that missed many of its ticks says so, so the median is never read off a sample the
/// reader cannot see the size of.
/// </para>
/// </remarks>
internal sealed class PlaybackTickTimes : IDisposable
{
    private readonly Func<long> _tickOfThePlayback;
    private readonly TickTimes _times = new();
    private readonly Thread _watch;

    private long _bytesTheWatchAllocated;
    private long _ticksMissed;
    private volatile bool _stopping;
    private volatile bool _timing;

    /// <summary>
    /// A watch over <paramref name="tickOfThePlayback"/>, started at once and timing nothing until
    /// <see cref="TimeTheTicksFromNow"/> is called: a scene opens its recording before the frames begin, and
    /// the ticks that opening plays are its setup and not the jump's.
    /// </summary>
    internal PlaybackTickTimes(Func<long> tickOfThePlayback)
    {
        ArgumentNullException.ThrowIfNull(tickOfThePlayback);

        _tickOfThePlayback = tickOfThePlayback;
        _watch = new Thread(WatchTheTick)
        {
            IsBackground = true,
            Name = "bench:playback-ticks",
        };
        _watch.Start();
    }

    /// <summary>How many of the playback's ticks have been timed.</summary>
    internal long TicksTimed => _times.Count;

    /// <summary>
    /// How many ticks the watch saw go by without timing them, because the playback had played more than one
    /// since it last looked. They are left out of the times rather than counted as one long tick.
    /// </summary>
    internal long TicksMissed => Interlocked.Read(ref _ticksMissed);

    /// <summary>The longest tick timed, in nanoseconds; 0 where none was.</summary>
    internal long MaximumNanoseconds => _times.MaximumNanoseconds;

    /// <summary>The bytes the watch's own thread has allocated, which a pass counts with its other threads'.</summary>
    internal long BytesAllocated => Interlocked.Read(ref _bytesTheWatchAllocated);

    /// <summary>Starts timing from the next tick the playback publishes.</summary>
    internal void TimeTheTicksFromNow() => _timing = true;

    /// <summary>
    /// Stops timing and ends the watch, so a tick played after the jump a caller measured - a host letting
    /// the playback go on at its own rate, say - is no reading of that jump's. Joining the watch here is also
    /// what lets the times be read from another thread: the histogram is written on the watch's own thread
    /// alone, and a join is the edge that makes those writes visible.
    /// </summary>
    internal void StopTimingTheTicks() => this.StopTheWatch();

    /// <summary>
    /// The tick at <paramref name="percent"/> by nearest rank, the rule every percentile of this engine's
    /// reports is taken by (<see cref="TickTimes.AtPercent"/>), in nanoseconds; 0 where none was timed.
    /// </summary>
    internal long AtPercent(int percent) => _times.AtPercent(percent);

    /// <summary>Stops the watch and waits for its thread.</summary>
    public void Dispose() => this.StopTheWatch();

    private void StopTheWatch()
    {
        _timing = false;
        _stopping = true;
        if (_watch.IsAlive)
        {
            _watch.Join();
        }
    }

    // One reading per tick the playback publishes. The tick is read without a lock, as the playback publishes
    // it for exactly that, and the clock is read right after the change so the interval is the tick's own.
    private void WatchTheTick()
    {
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        var seen = _tickOfThePlayback();
        var at = Stopwatch.GetTimestamp();
        while (!_stopping)
        {
            var now = _tickOfThePlayback();
            if (now == seen)
            {
                // Yielding and not spinning: the playback's pool wants every core it can have, and a tick is
                // long enough that the thread is back before the next one ends.
                Thread.Yield();
                continue;
            }

            var measured = Stopwatch.GetTimestamp();
            TheInterval(now - seen, measured - at);
            seen = now;
            at = measured;
        }

        Interlocked.Exchange(ref _bytesTheWatchAllocated, GC.GetAllocatedBytesForCurrentThread() - bytes);
    }

    // One tick of the playback, or a run of them the watch did not get between. A run is counted and not
    // timed: dividing it would report a tick nobody measured. A tick that went backwards is a playback that
    // rebuilt its world for a jump behind where it stood, which is no tick of a recording at all.
    private void TheInterval(long ticksPlayed, long timestamps)
    {
        if (!_timing)
        {
            return;
        }

        if (ticksPlayed < 1)
        {
            return;
        }

        if (ticksPlayed > 1)
        {
            _ = Interlocked.Add(ref _ticksMissed, ticksPlayed);
            return;
        }

        _times.Add(ScenarioMeasurement.Nanoseconds(timestamps, Stopwatch.Frequency));
    }
}
