// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;

namespace Economicon.Core;

/// <summary>
/// Records named zones of work with the time each took. The host hands in the time source, so this assembly
/// reads no clock itself, and it records only while <see cref="Capturing"/> is on. A profiler belongs to one
/// thread, which opens zones with <see cref="OpenZone(string)"/>, and to the chunks of the parallel calls that
/// thread makes, which open theirs with <see cref="OpenZone(string, in Chunk)"/>: each thread of the scheduler
/// keeps the latest <c>capacity</c> zones it closed, in a ring of its own.
/// </summary>
/// <remarks>
/// What was recorded is read between parallel calls, when no chunk is running. Callers on different threads
/// that share a scheduler, as worlds do, each bring a profiler of their own.
/// </remarks>
public sealed class Profiler
{
    private const int OwningThread = 0;

    private readonly TimeProvider _time;

    // One ring for each thread number a scheduler hands out, the calling thread's first. A thread's number
    // reaches a zone through the chunk it is running and never through anything the thread itself holds
    // (progress.md, T5).
    private readonly ZoneRing[] _rings;

    /// <summary>A profiler for one thread, which opens no zone inside a chunk on any other.</summary>
    public Profiler(TimeProvider time, int capacity)
        : this(time, capacity, threadCount: 1)
    {
    }

    /// <summary>
    /// A profiler for a thread and the chunks of the calls it makes to a scheduler of
    /// <paramref name="threadCount"/> threads. Each thread keeps <paramref name="capacity"/> zones.
    /// </summary>
    public Profiler(TimeProvider time, int capacity, int threadCount)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(threadCount);

        _time = time;
        _rings = new ZoneRing[threadCount];
        for (var thread = 0; thread < threadCount; thread++)
        {
            _rings[thread] = new ZoneRing(time, capacity, thread);
        }
    }

    /// <summary>
    /// Whether zones are recorded: off until the host switches a capture on. A zone opened while it is off
    /// costs this one check: it records nothing and reads no time, when it opens or when it closes. A zone
    /// opened while it is on is recorded when it closes, whatever the switch says by then.
    /// </summary>
    /// <remarks>Set between parallel calls, not while one is running, as a job's log context is.</remarks>
    public bool Capturing { get; set; }

    /// <summary>Zones closed since the profiler was made, including those whose records were overwritten.</summary>
    public long ZonesClosed
    {
        get
        {
            var closed = 0L;
            foreach (var ring in _rings)
            {
                closed += ring.ZonesClosed;
            }

            return closed;
        }
    }

    public int RecordCount
    {
        get
        {
            var records = 0;
            foreach (var ring in _rings)
            {
                records += ring.RecordCount;
            }

            return records;
        }
    }

    /// <summary>Timestamp units per second of the time source: what turns a record's times into seconds.</summary>
    public long TimestampFrequency => _time.TimestampFrequency;

    /// <summary>How many threads the profiler keeps a ring for: the one it belongs to and the scheduler's.</summary>
    public int ThreadCount => _rings.Length;

    /// <summary>
    /// Zones closed on one thread, including those whose records were overwritten. Read around a span of
    /// work - a tick - the difference between two readings is how many zones that thread closed in it, which
    /// is how a capture tells what it holds from what the ring lost (work/m2-run-reports/progress.md, T5).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The profiler was not made for that thread.</exception>
    public long ZonesClosedOn(int thread) => RingOf(thread).ZonesClosed;

    /// <summary>How many of that thread's zones it still holds: its ring's capacity at the most.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The profiler was not made for that thread.</exception>
    public int RecordCountOn(int thread) => RingOf(thread).RecordCount;

    /// <summary>
    /// The record at <paramref name="index"/> of one thread's own ring, counted from the oldest it holds.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The profiler was not made for that thread, or it holds no record there.
    /// </exception>
    public ZoneRecord GetRecordOn(int thread, int index)
    {
        var ring = RingOf(thread);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, ring.RecordCount);

        return ring.GetRecord(index);
    }

    /// <summary>Opens a zone on the thread the profiler belongs to, outside any chunk.</summary>
    public Zone OpenZone(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return Capturing ? _rings[OwningThread].Open(name) : default;
    }

    /// <summary>
    /// Opens a zone inside <paramref name="chunk"/>, recorded under the number of the thread that is running
    /// it (<see cref="Chunk.ThreadNumber"/>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The chunk runs on a thread the profiler was not made for.
    /// </exception>
    public Zone OpenZone(string name, in Chunk chunk)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (chunk.ThreadNumber >= _rings.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(chunk),
                FormattableString.Invariant(
                    $"The chunk is running on thread {chunk.ThreadNumber} of its scheduler, and this profiler was made for {_rings.Length}: make the profiler for as many threads as the scheduler has."));
        }

        return Capturing ? _rings[chunk.ThreadNumber].Open(name) : default;
    }

    /// <summary>
    /// The record at <paramref name="index"/>: thread by thread from the calling thread's, each thread's
    /// counted from the oldest it holds.
    /// </summary>
    public ZoneRecord GetRecord(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, RecordCount);

        var thread = 0;
        var ofItsThread = index;
        while (ofItsThread >= _rings[thread].RecordCount)
        {
            ofItsThread -= _rings[thread].RecordCount;
            thread++;
        }

        return _rings[thread].GetRecord(ofItsThread);
    }

    private ZoneRing RingOf(int thread)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(thread);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(thread, _rings.Length);

        return _rings[thread];
    }
}
