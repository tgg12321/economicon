// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Render;

// The checking and packing of one set's replacement, waiting for a thread of the pool. One of these serves a
// set for its whole life and carries the records handed over: a work item the pool runs as it is costs no
// allocation to queue, where a delegate is wrapped in one first (dotnet/runtime ThreadPoolWorkQueue.cs,
// UnsafeQueueUserWorkItem; progress.md, T2).
internal sealed class CellRecordPacking(CellRecords owner) : IThreadPoolWorkItem
{
    private ReadOnlyMemory<CellRecord> _records;

    // Takes the records to check and pack. Called on the thread handing them over, before the queueing that
    // publishes them to whichever thread of the pool runs the work.
    internal void Take(ReadOnlyMemory<CellRecord> records) => _records = records;

    public void Execute()
    {
        // Let go of the caller's memory as the work starts, so a set between replacements keeps nothing of it
        // alive: for a planet that is megabytes of records the caller may already have finished with.
        var records = _records;
        _records = default;
        owner.PackAndArm(records);
    }
}
