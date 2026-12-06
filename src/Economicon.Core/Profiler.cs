// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// Records named zones of work with the time each took, keeping the latest <c>capacity</c> of them. The host
/// hands in the time source, so this assembly reads no clock itself. One profiler is written by one thread.
/// </summary>
public sealed class Profiler
{
    private readonly TimeProvider _time;

    // A ring: once full, each closed zone overwrites the oldest record, so a long run keeps its latest zones
    // in fixed memory and a zone costs the same from the first tick to the last.
    private readonly ZoneRecord[] _records;
    private int _next;

    public Profiler(TimeProvider time, int capacity)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        _time = time;
        _records = new ZoneRecord[capacity];
    }

    /// <summary>Zones closed since the profiler was made, including those whose records were overwritten.</summary>
    public long ZonesClosed { get; private set; }

    public int RecordCount => ZonesClosed < _records.Length ? (int)ZonesClosed : _records.Length;

    /// <summary>Timestamp units per second of the time source: what turns a record's times into seconds.</summary>
    public long TimestampFrequency => _time.TimestampFrequency;

    private int Oldest => ZonesClosed < _records.Length ? 0 : _next;

    public Zone OpenZone(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return new Zone(this, name, _time.GetTimestamp());
    }

    /// <summary>The record at <paramref name="index"/>, counted from the oldest one held.</summary>
    public ZoneRecord GetRecord(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, RecordCount);

        return _records[(Oldest + index) % _records.Length];
    }

    internal void Close(string name, long start)
    {
        _records[_next] = new ZoneRecord(name, start, _time.GetTimestamp() - start);
        _next = _next + 1 == _records.Length ? 0 : _next + 1;
        ZonesClosed++;
    }
}
