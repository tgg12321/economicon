// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.ExceptionServices;

namespace Economicon.Core.Tests;

/// <summary>How the allocation tests count bytes: the work runs on a thread of its own.</summary>
internal static class NewThread
{
    /// <summary>The bytes the thread that ran <paramref name="work"/>, and nothing else, allocated in its whole life.</summary>
    public static long BytesAllocatedBy(Action work)
    {
        // Read before and after on the test's own thread, the counter can move with no allocation: when a
        // background collection ends its mark phase the runtime drops every thread's allocation buffer without
        // taking the unused part off the thread's count (up to 8 KB; progress.md, T16). A thread that has
        // allocated nothing has no buffer to drop, so on it any byte counted is a byte allocated.
        var allocated = 0L;
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                work();
                allocated = GC.GetAllocatedBytesForCurrentThread();
            }
            catch (Exception exception)
            {
                // Left to leave this thread it would end the test host; the test's thread throws it instead.
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });

        // Start would carry the test's execution context over, and the new thread allocates 200 bytes for it
        // before the work begins.
        thread.UnsafeStart();
        thread.Join();
        failure?.Throw();
        return allocated;
    }
}
