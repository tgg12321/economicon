// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The thread <c>econ</c> hands a <see cref="SnapshotWriter"/>: it compresses and writes the saves the world's
/// own thread asks for, and nothing else runs on it. The engine starts no thread of its own for this, so this
/// is where a save's work lives when the engine is driven by <c>econ</c>; a game host writes the same dozen
/// lines of its own (work/m2-snapshots/goal.md, "The background worker"). It keeps what each save cost on
/// this thread, which is where a benchmark pass reads the background cost of a save from: no other thread can
/// read this one's byte counter.
/// </summary>
/// <remarks>
/// A thread of its own and not the thread pool: the work blocks for as long as a disk takes, a pool thread
/// blocked that long keeps other work from starting, and this thread is wanted for this one job for the life
/// of the run (<see href="https://learn.microsoft.com/en-us/dotnet/standard/threading/the-managed-thread-pool"/>,
/// "When not to use thread pool threads").
/// </remarks>
public sealed class SnapshotWriteThread : IDisposable
{
    private readonly Thread _thread;
    private readonly TimeProvider _time;
    private readonly SaveCost[] _costs;
    private int _recorded;

    /// <summary>
    /// Starts the thread and the writer it drives: <paramref name="pooledCopyCount"/> reused copies of
    /// <paramref name="world"/>, each written as chunks of <paramref name="chunkSizeBytes"/> bytes, timed on
    /// <paramref name="time"/>, with room to remember what the first <paramref name="savesRecorded"/> saves
    /// cost on this thread.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> or <paramref name="time"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// As <see cref="SnapshotWriter"/>'s own, or room for fewer than no saves.
    /// </exception>
    public SnapshotWriteThread(
        World world, int pooledCopyCount, int chunkSizeBytes, TimeProvider time, int savesRecorded)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfNegative(savesRecorded);
        _time = time;
        _costs = new SaveCost[savesRecorded];
        Writer = new SnapshotWriter(world, pooledCopyCount, chunkSizeBytes);
        _thread = new Thread(WriteSavesUntilStopped)
        {
            // A run that forgets to dispose this must still be able to exit, as the job pool's workers are.
            IsBackground = true,
            Name = "Economicon snapshot saves",
        };
        _thread.Start();
    }

    /// <summary>The writer this thread drives: what a scenario or a host asks for a save through.</summary>
    public SnapshotWriter Writer { get; }

    /// <summary>
    /// What a save threw, or nothing. A save fails on this thread and not on the one that asked for it, so
    /// without this a run that could not write its saves would report that it had.
    /// </summary>
    public Exception? Failure { get; private set; }

    /// <summary>
    /// How many saves this thread has remembered the cost of: every save it has written, up to the room it
    /// was given. Read by any thread.
    /// </summary>
    public int SavesRecorded => Math.Min(Volatile.Read(ref _recorded), _costs.Length);

    /// <summary>
    /// What the <paramref name="index"/>th save cost on this thread, from 0. Read once the save is written,
    /// which <see cref="SavesRecorded"/> says.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">No save of that number has been written here.</exception>
    public SaveCost GetSave(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, SavesRecorded);
        return _costs[index];
    }

    /// <summary>
    /// Writes the saves already asked for, ends the thread and disposes the writer. Called by whoever made
    /// this, once the world it saves has stopped ticking.
    /// </summary>
    public void Dispose()
    {
        WaitForTheSavesAskedFor();
        Writer.Dispose();
    }

    /// <summary>
    /// Writes the saves already asked for and ends the thread, for a host that reads what they cost before
    /// it disposes this. No save asked for after it is taken, and calling it twice does nothing the first
    /// call did not.
    /// </summary>
    public void WaitForTheSavesAskedFor()
    {
        Writer.Stop();
        _thread.Join();
    }

    // The root of a thread, which is where a host catches what its work threw: nothing above would see it,
    // and a save that failed is a fact the run has to report.
    private void WriteSavesUntilStopped()
    {
        try
        {
            while (WriteOneSaveAndWhatItCost())
            {
            }
        }
        catch (Exception failure)
        {
            Failure = failure;
        }
    }

    // One save, with what it cost this thread beside it: the clock either side of the work alone - the wait
    // for a save is not the save's cost - and this thread's own byte counter, which only this thread reads.
    private bool WriteOneSaveAndWhatItCost()
    {
        if (!Writer.WaitForASave())
        {
            return false;
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var started = _time.GetTimestamp();
        Writer.WriteTheSaveWaiting();
        var cost = new SaveCost(
            _time.GetTimestamp() - started,
            GC.GetAllocatedBytesForCurrentThread() - allocated,
            Writer.Progress.TotalBytes);

        // The count last, as the writer's own is: it is what tells another thread the cost is there to read.
        var save = _recorded;
        if (save < _costs.Length)
        {
            _costs[save] = cost;
        }

        Volatile.Write(ref _recorded, save + 1);
        return true;
    }
}
