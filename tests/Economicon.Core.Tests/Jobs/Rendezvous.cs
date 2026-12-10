// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Tests.Jobs;

/// <summary>
/// Makes every thread of a scheduler take part in a call: the first chunk each thread runs waits here until
/// all of them have arrived, so none can finish the job before the others have woken. Which thread runs which
/// chunk is left to chance everywhere else, and a test that needs a worker to have run one cannot leave it
/// there. Waiting allocates nothing, so an allocation test can use it.
/// </summary>
internal sealed class Rendezvous(int threadCount)
{
    // Far longer than a thread takes to wake on the busiest machine, and only ever reached by a scheduler
    // that is broken: a passing test never waits on it.
    private const long GiveUpAfterMilliseconds = 30_000;

    // One flag per thread number, written only by that thread.
    private readonly bool[] _arrived = new bool[threadCount];

    private int _arrivals;

    /// <summary>Lets the threads meet again, on the next call.</summary>
    public void Reset()
    {
        Array.Clear(_arrived);
        _arrivals = 0;
    }

    /// <summary>Called at the start of a chunk: waits, the first time a thread calls it, for all the others.</summary>
    /// <exception cref="TimeoutException">Some thread of the scheduler never ran a chunk.</exception>
    public void Arrive(int threadNumber)
    {
        if (_arrived[threadNumber])
        {
            return;
        }

        _arrived[threadNumber] = true;
        Interlocked.Increment(ref _arrivals);
        var giveUpAt = Environment.TickCount64 + GiveUpAfterMilliseconds;
        while (Volatile.Read(ref _arrivals) < threadCount)
        {
            if (Environment.TickCount64 > giveUpAt)
            {
                throw new TimeoutException(
                    $"Only {Volatile.Read(ref _arrivals)} of the {threadCount} threads that were to meet in a chunk arrived.");
            }

            Thread.Yield();
        }
    }
}
