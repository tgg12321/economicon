// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// The zones one thread closed, the latest <c>capacity</c> of them. Only that thread writes it, so closing a
/// zone takes no lock and waits for no other thread (work/m1-jobs/progress.md, T5).
/// </summary>
internal sealed class ZoneRing(TimeProvider time, int capacity, int threadNumber)
{
    // Once full, each closed zone overwrites the oldest record, so a long run keeps its latest zones in fixed
    // memory and a zone costs the same from the first tick to the last.
    private readonly ZoneRecord[] _records = new ZoneRecord[capacity];
    private int _next;

    /// <summary>Zones closed on this thread, including those whose records were overwritten.</summary>
    public long ZonesClosed { get; private set; }

    public int RecordCount => ZonesClosed < _records.Length ? (int)ZonesClosed : _records.Length;

    private int Oldest => ZonesClosed < _records.Length ? 0 : _next;

    public Zone Open(string name) => new(this, name, time.GetTimestamp());

    /// <summary>The record at <paramref name="index"/>, counted from the oldest one held.</summary>
    public ZoneRecord GetRecord(int index) => _records[(Oldest + index) % _records.Length];

    public void Close(string name, long start)
    {
        _records[_next] = new ZoneRecord(name, start, time.GetTimestamp() - start) { ThreadNumber = threadNumber };
        _next = _next + 1 == _records.Length ? 0 : _next + 1;
        ZonesClosed++;
    }
}
