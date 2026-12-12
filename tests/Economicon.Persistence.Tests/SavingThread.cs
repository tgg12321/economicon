// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence.Tests;

/// <summary>
/// The thread a test hands a <see cref="SnapshotWriter"/>, standing for the one <c>econ</c> and a game host
/// hand in: it writes the saves the sim thread asks for, one after another, until the writer is stopped.
/// </summary>
internal sealed class SavingThread : IDisposable
{
    /// <summary>Long enough that a save of a test's world is written well inside it on a busy PC.</summary>
    internal static readonly TimeSpan LongEnough = TimeSpan.FromSeconds(10);

    private readonly SemaphoreSlim _written = new(0);
    private readonly SnapshotWriter _writer;
    private readonly Thread _thread;

    internal SavingThread(SnapshotWriter writer)
    {
        _writer = writer;
        _thread = new Thread(WriteWhatIsAskedFor)
        {
            IsBackground = true,
            Name = "snapshot saves (the test's host thread)",
        };
        _thread.Start();
    }

    /// <summary>The managed id of this thread, which is the thread a save must be written on.</summary>
    internal int ThreadId => _thread.ManagedThreadId;

    /// <summary>What writing a save threw, or nothing.</summary>
    internal Exception? Failure { get; private set; }

    /// <summary>Whether <paramref name="saves"/> more saves were written inside <see cref="LongEnough"/>.</summary>
    internal bool WaitUntilItHasWritten(int saves)
    {
        for (var at = 0; at < saves; at++)
        {
            if (!_written.Wait(LongEnough))
            {
                return false;
            }
        }

        return true;
    }

    public void Dispose()
    {
        _writer.Stop();
        _thread.Join(LongEnough);
        _written.Dispose();
    }

    // The root of a thread, which is where a host catches what its work threw: the exception is kept for
    // the test to name rather than ending the test run.
    private void WriteWhatIsAskedFor()
    {
        try
        {
            while (_writer.WriteOneSave())
            {
                _written.Release();
            }
        }
        catch (Exception failure)
        {
            Failure = failure;
        }
    }
}
