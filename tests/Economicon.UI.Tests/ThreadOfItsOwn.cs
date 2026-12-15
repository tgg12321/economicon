// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.ExceptionServices;

namespace Economicon.UI.Tests;

/// <summary>
/// Work running on a thread of its own, which <see cref="Join"/> waits for. A thread and not a task, because
/// waiting on a task can run it on the waiting thread and a test of what another thread sees would prove
/// nothing. What the work threw is rethrown on the thread that joins: left unhandled on a thread of its own it
/// would end the test process with nothing to read.
/// </summary>
internal sealed class ThreadOfItsOwn
{
    private readonly Thread _thread;
    private ExceptionDispatchInfo? _failure;

    public ThreadOfItsOwn(Action work)
    {
        _thread = new Thread(() =>
        {
            try
            {
                work();
            }
            catch (Exception problem)
            {
                _failure = ExceptionDispatchInfo.Capture(problem);
            }
        })
        { IsBackground = true };
        _thread.Start();
    }

    /// <summary>The identity of the thread, so a test can say it is not its own.</summary>
    public int Id => _thread.ManagedThreadId;

    public void Join()
    {
        _thread.Join();
        _failure?.Throw();
    }
}
