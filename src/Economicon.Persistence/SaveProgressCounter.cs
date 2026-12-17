// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// The <see cref="SaveProgress"/> of the save being written or read, counted by the thread doing it and read
/// by any thread. The numbers are read one after the other, so a reading taken as one save ends and another
/// starts can hold the one's total and the other's bytes done; a reading while a save runs, which is what a
/// host takes, holds that save's own four.
/// </summary>
internal sealed class SaveProgressCounter
{
    private long _doneBytes;
    private long _totalBytes;
    private int _doneChunks;
    private int _totalChunks;

    /// <summary>
    /// A save of <paramref name="totalBytes"/> in <paramref name="totalChunks"/> chunks starting, with none
    /// of it done.
    /// </summary>
    internal void Starts(long totalBytes, int totalChunks)
    {
        // Done first: a reader between the writes sees nothing done rather than a done past the total.
        Volatile.Write(ref _doneBytes, 0);
        Volatile.Write(ref _doneChunks, 0);
        Volatile.Write(ref _totalBytes, totalBytes);
        Volatile.Write(ref _totalChunks, totalChunks);
    }

    /// <summary>
    /// What is left to do, learned while the work runs: a load knows the save's chunk count only once it has
    /// taken the file apart, and a load of a stream that cannot say its length learns its bytes as it reads.
    /// Both are raised rather than replaced, so the bytes already counted stay counted.
    /// </summary>
    internal void AlsoHolds(long totalBytes, int totalChunks)
    {
        Volatile.Write(ref _totalBytes, Volatile.Read(ref _totalBytes) + totalBytes);
        Volatile.Write(ref _totalChunks, Volatile.Read(ref _totalChunks) + totalChunks);
    }

    /// <summary>Another <paramref name="bytes"/> done. Called by the working thread alone.</summary>
    internal void Did(long bytes) => Volatile.Write(ref _doneBytes, Volatile.Read(ref _doneBytes) + bytes);

    /// <summary>Another chunk of <paramref name="bytes"/> done. Called by the working thread alone.</summary>
    internal void DidAChunk(long bytes)
    {
        Did(bytes);
        Volatile.Write(ref _doneChunks, Volatile.Read(ref _doneChunks) + 1);
    }

    internal SaveProgress Read()
    {
        var doneBytes = Volatile.Read(ref _doneBytes);
        var doneChunks = Volatile.Read(ref _doneChunks);
        return new SaveProgress(
            doneBytes,
            Volatile.Read(ref _totalBytes),
            doneChunks,
            Volatile.Read(ref _totalChunks));
    }
}
