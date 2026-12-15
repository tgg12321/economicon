// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// Writes snapshots of one world on a thread the host hands in, so an autosave never takes time or workers
/// from a tick (design section 4.2; work/m2-snapshots/goal.md, "The background worker"). Nothing here starts
/// a thread: the host runs <see cref="WriteOneSave"/> on a thread of its own making, and the engine does the
/// compressing and writing there.
/// </summary>
/// <remarks>
/// <para>
/// Two threads use one writer. The world's own thread calls <see cref="TrySave"/> at a tick boundary, which
/// copies every store into one of the pooled snapshots and hands it over; the host's thread calls
/// <see cref="WriteOneSave"/> in a loop, which compresses and writes whatever waits. The sim thread never
/// waits for a disk: when every pooled copy is still being written, its save is refused and counted
/// (work/m2-snapshots/questions.md, A4).
/// </para>
/// <para>
/// The pool is what lets the world go on ticking: a copy handed over is the writing thread's until it is
/// written, and the next save takes another. A writer of one pooled copy writes one save at a time and
/// refuses any save asked for meanwhile; a writer of more queues that many, in the order they were taken.
/// </para>
/// </remarks>
public sealed class SnapshotWriter : IDisposable
{
    /// <summary>What a world faulted since the writer was built names as the call it refused.</summary>
    private const string TrySaveCall = nameof(SnapshotWriter) + "." + nameof(TrySave);

    private readonly World _world;
    private readonly WorldSnapshot[] _pool;
    private readonly Stream?[] _destinations;
    private readonly SaveProgressCounter _progress = new();

    // One permit a save handed over, and one more for a stop, so the host's thread waits on a real
    // condition and nothing here spins or sleeps.
    private readonly SemaphoreSlim _waiting = new(0);
    private readonly int _chunkSizeBytes;

    // Written by the world's thread alone and read by the host's; and the other way about. Neither thread
    // ever writes the other's, which is what keeps a save free of a lock on the sim thread's side.
    private long _taken;
    private long _written;
    private long _refused;
    private volatile bool _stopped;

    /// <summary>
    /// A writer of <paramref name="world"/>'s snapshots: <paramref name="pooledCopyCount"/> copies of it,
    /// reused save after save, each written as chunks of <paramref name="chunkSizeBytes"/> of the
    /// snapshot's own bytes. The world must be between two ticks, as a snapshot of it is taken here to give
    /// every pooled copy its buffers.
    /// </summary>
    /// <remarks>
    /// Each pooled copy is written to nowhere once here, so that every save a host asks for later costs the
    /// same on the thread it is written on. Building a writer therefore costs a save of this world per
    /// pooled copy, which is a load-time cost and never a tick's.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pooledCopyCount"/> is below one, or <paramref name="chunkSizeBytes"/> is outside what
    /// <see cref="WorldSnapshot.WriteTo(System.IO.Stream, int)"/> takes.
    /// </exception>
    /// <exception cref="Economicon.Sim.WorldFaultedException">A tick of the world failed.</exception>
    /// <exception cref="InvalidOperationException">The world is not at a tick boundary.</exception>
    public SnapshotWriter(World world, int pooledCopyCount, int chunkSizeBytes)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentOutOfRangeException.ThrowIfLessThan(pooledCopyCount, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkSizeBytes, SnapshotChunks.SmallestChunkBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(chunkSizeBytes, SnapshotChunks.LargestChunkBytes);
        _world = world;
        _chunkSizeBytes = chunkSizeBytes;
        _destinations = new Stream?[pooledCopyCount];
        _pool = new WorldSnapshot[pooledCopyCount];
        for (var copy = 0; copy < _pool.Length; copy++)
        {
            _pool[copy] = WorldSnapshot.Of(world);

            // Here and not on the copy's first save: a pool of many copies would otherwise report every one
            // of its first saves as the cost of that copy's chunk buffers rather than of a save.
            _pool[copy].PrepareToWriteAt(chunkSizeBytes);
        }
    }

    /// <summary>How far the save being written has got, or the last one if none is. Read by any thread.</summary>
    public SaveProgress Progress => _progress.Read();

    /// <summary>How many saves have been written in full.</summary>
    public long SavesWritten => Volatile.Read(ref _written);

    /// <summary>
    /// How many saves were refused: those asked for while every pooled copy was still being written, and
    /// those asked for after <see cref="Stop"/>.
    /// </summary>
    public long SavesRefused => Volatile.Read(ref _refused);

    /// <summary>
    /// Copies the world into a pooled snapshot and hands it to the host's thread to compress and write to
    /// <paramref name="to"/>, and answers whether it was taken. Called on the world's own thread at a tick
    /// boundary; it neither allocates nor waits for the writing of any save.
    /// </summary>
    /// <remarks>
    /// False means every pooled copy is still being written and this save was refused: nothing was copied
    /// and nothing will be written to <paramref name="to"/>. The host decides what that means - an autosave
    /// skipped, a bar left as it was - and <see cref="SavesRefused"/> counts them.
    /// </remarks>
    /// <param name="to">Where the save's bytes go. The host owns it, and nothing here closes it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="to"/> is null.</exception>
    /// <exception cref="Economicon.Sim.WorldFaultedException">
    /// A tick of the world failed: its stores hold half of a tick that did not happen, so no save is taken
    /// of them and <see cref="SavesRefused"/> does not count the refusal.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The world is not at a tick boundary (<see cref="WorldSnapshot.Of"/>).
    /// </exception>
    public bool TrySave(Stream to)
    {
        ArgumentNullException.ThrowIfNull(to);

        // Before the pool is looked at: a faulted world is a program error and never the ordinary refusal a
        // host reads off SavesRefused, however many copies happen to be waiting to be written.
        _world.ThrowIfFaulted(TrySaveCall);
        if (_stopped || _taken - Volatile.Read(ref _written) == _pool.Length)
        {
            _refused++;
            return false;
        }

        var copy = (int)(_taken % _pool.Length);
        _pool[copy].TakeAgain();
        _destinations[copy] = to;

        // The count last: it is what tells the host's thread the copy and its stream are ready to write.
        Volatile.Write(ref _taken, _taken + 1);
        _waiting.Release();
        return true;
    }

    /// <summary>
    /// Compresses and writes the save that has waited longest, and answers whether there was one. Waits for
    /// a save until there is one or the writer is stopped, so the host's thread is
    /// <c>while (writer.WriteOneSave()) { }</c> and nothing else. One thread at a time.
    /// </summary>
    /// <remarks>
    /// False means the writer was stopped and no save is left: every save handed over before
    /// <see cref="Stop"/> is written first. What the stream throws is thrown here, on the host's thread, and
    /// the pooled copy is freed either way, so a failed save does not cost the pool a copy.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The writer has been disposed.</exception>
    public bool WriteOneSave()
    {
        if (!WaitForASave())
        {
            return false;
        }

        WriteTheSaveWaiting();
        return true;
    }

    /// <summary>
    /// Waits until a save is there to write or the writer is stopped, and answers whether there is one. The
    /// host's thread then calls <see cref="WriteTheSaveWaiting"/>. Apart from the writing for a host that
    /// times or counts what a save costs: this call is the waiting and nothing else, so what the next one
    /// costs is the save's own work (<c>SnapshotWriteThread</c>).
    /// </summary>
    /// <exception cref="ObjectDisposedException">The writer has been disposed.</exception>
    public bool WaitForASave()
    {
        _waiting.Wait();
        return Volatile.Read(ref _taken) != _written;
    }

    /// <summary>
    /// Compresses and writes the save <see cref="WaitForASave"/> found, on the host's thread. One thread at a
    /// time, and only after that call answered true.
    /// </summary>
    /// <remarks>
    /// What the stream throws is thrown here, and the pooled copy is freed either way, so a failed save does
    /// not cost the pool a copy.
    /// </remarks>
    public void WriteTheSaveWaiting()
    {
        var copy = (int)(_written % _pool.Length);
        try
        {
            _pool[copy].WriteTo(_destinations[copy]!, _chunkSizeBytes, _progress);
        }
        finally
        {
            _destinations[copy] = null;
            Volatile.Write(ref _written, _written + 1);
        }
    }

    /// <summary>
    /// Lets the host's thread leave its loop once the saves already handed over are written. Saves asked
    /// for after it are refused, and calling it twice does nothing the first call did not. A save handed
    /// over in the same moment as the stop may be taken and never written, so a host stops the writer once
    /// the world it saves has stopped ticking.
    /// </summary>
    public void Stop()
    {
        _stopped = true;
        _waiting.Release();
    }

    /// <summary>
    /// Stops the writer, for a host that has already joined the thread it handed in: a thread still inside
    /// <see cref="WriteOneSave"/> is given <see cref="ObjectDisposedException"/>. The pooled copies and
    /// their buffers go when nothing holds the writer.
    /// </summary>
    public void Dispose()
    {
        Stop();
        _waiting.Dispose();
    }
}
