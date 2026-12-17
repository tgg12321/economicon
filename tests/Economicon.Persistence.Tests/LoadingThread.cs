// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence.Tests;

/// <summary>
/// The thread a test hands a load, standing in for the host's background worker: it reads the save once and
/// keeps whatever the read threw, so a test can see which thread the reading, checking and remapping ran on.
/// </summary>
internal sealed class LoadingThread : IDisposable
{
    /// <summary>Long enough for a load of a test's save on a busy machine, past which something is wrong.</summary>
    internal static readonly TimeSpan LongEnough = TimeSpan.FromSeconds(10);

    private readonly SemaphoreSlim _read = new(initialCount: 0);
    private readonly Thread _thread;

    internal LoadingThread(SaveLoad load)
    {
        _thread = new Thread(() => Read(load))
        {
            IsBackground = true,
            Name = "a save being loaded (the test's host thread)",
        };

        _thread.Start();
    }

    /// <summary>The managed id of the thread the host handed the load.</summary>
    internal int ThreadId => _thread.ManagedThreadId;

    /// <summary>What the read threw, where it was refused.</summary>
    internal Exception? Failure { get; private set; }

    /// <summary>Whether the save was read, or refused, within <see cref="LongEnough"/>.</summary>
    internal bool WaitUntilItHasRead() => _read.Wait(LongEnough);

    public void Dispose()
    {
        _thread.Join(LongEnough);
        _read.Dispose();
    }

    // The host's worker is where a load's failure surfaces, so the thread keeps it for the test to read
    // rather than taking the process down with it.
    private void Read(SaveLoad load)
    {
        try
        {
            load.ReadTheSave();
        }
        catch (Exception failure)
        {
            Failure = failure;
        }
        finally
        {
            _read.Release();
        }
    }
}
