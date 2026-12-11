// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The thread <c>econ</c> hands a <see cref="SnapshotWriter"/>: it compresses and writes the saves the world's
/// own thread asks for, and nothing else runs on it. The engine starts no thread of its own for this, so this
/// is where a save's work lives when the engine is driven by <c>econ</c>; a game host writes the same dozen
/// lines of its own (work/m2-snapshots/goal.md, "The background worker").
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

    /// <summary>
    /// Starts the thread and the writer it drives: <paramref name="pooledCopyCount"/> reused copies of
    /// <paramref name="world"/>, each written as chunks of <paramref name="chunkSizeBytes"/> bytes.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">As <see cref="SnapshotWriter"/>'s own.</exception>
    public SnapshotWriteThread(World world, int pooledCopyCount, int chunkSizeBytes)
    {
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
    /// Writes the saves already asked for, ends the thread and disposes the writer. Called by whoever made
    /// this, once the world it saves has stopped ticking.
    /// </summary>
    public void Dispose()
    {
        Writer.Stop();
        _thread.Join();
        Writer.Dispose();
    }

    // The root of a thread, which is where a host catches what its work threw: nothing above would see it,
    // and a save that failed is a fact the run has to report.
    private void WriteSavesUntilStopped()
    {
        try
        {
            while (Writer.WriteOneSave())
            {
            }
        }
        catch (Exception failure)
        {
            Failure = failure;
        }
    }
}
