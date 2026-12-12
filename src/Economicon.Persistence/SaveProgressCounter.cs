// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// The <see cref="SaveProgress"/> of the save being written, counted by the thread writing it and read by
/// any thread. The two numbers are read one after the other, so a reading taken as one save ends and
/// another starts can hold the one's total and the other's bytes done; a reading while a save is written,
/// which is what a host takes, holds that save's own two.
/// </summary>
internal sealed class SaveProgressCounter
{
    private long _done;
    private long _total;

    /// <summary>A save of <paramref name="totalBytes"/> starting, with none of it done.</summary>
    internal void Starts(long totalBytes)
    {
        // Done first: a reader between the two writes sees no bytes done rather than a done past the total.
        Volatile.Write(ref _done, 0);
        Volatile.Write(ref _total, totalBytes);
    }

    /// <summary>Another <paramref name="bytes"/> of the save written. Called by the writing thread alone.</summary>
    internal void Did(long bytes) => Volatile.Write(ref _done, Volatile.Read(ref _done) + bytes);

    internal SaveProgress Read()
    {
        var done = Volatile.Read(ref _done);
        return new SaveProgress(done, Volatile.Read(ref _total));
    }
}
