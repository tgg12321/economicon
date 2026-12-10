// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.ExceptionServices;

namespace Economicon.Core.Tests.Jobs;

/// <summary>
/// Runs several callers of one scheduler, each on a thread of its own as a world's tick is, and waits for
/// them all.
/// </summary>
internal static class CallerThreads
{
    // Far longer than any caller needs on the busiest machine, and only ever reached when a caller is stuck:
    // a passing test never waits on it.
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(30);

    /// <summary>Calls <paramref name="call"/> with 0, 1, 2 and so on, each on its own thread.</summary>
    /// <exception cref="TimeoutException">A caller never finished.</exception>
    public static void RunEachOnItsOwn(int callers, Action<int> call)
    {
        var failures = new Exception?[callers];
        var threads = new Thread[callers];
        for (var caller = 0; caller < callers; caller++)
        {
            threads[caller] = Start(caller, call, failures);
        }

        var giveUpAt = Environment.TickCount64 + (long)GiveUpAfter.TotalMilliseconds;
        for (var caller = 0; caller < callers; caller++)
        {
            var left = Math.Max(0, giveUpAt - Environment.TickCount64);
            if (!threads[caller].Join(TimeSpan.FromMilliseconds(left)))
            {
                throw new TimeoutException($"Caller {caller} had not finished after {GiveUpAfter.TotalSeconds} s.");
            }
        }

        if (failures.FirstOrDefault(failure => failure is not null) is { } first)
        {
            ExceptionDispatchInfo.Throw(first);
        }
    }

    /// <summary>Starts <paramref name="call"/> on a thread of its own and returns without waiting for it.</summary>
    public static Thread Start(Action call) => Start(caller: 0, _ => call(), new Exception?[1]);

    private static Thread Start(int caller, Action<int> call, Exception?[] failures)
    {
        // Background, so a caller that is stuck fails its test and does not also keep the test host alive.
        var thread = new Thread(() => failures[caller] = Record.Exception(() => call(caller))) { IsBackground = true };
        thread.Start();
        return thread;
    }

    private static class Record
    {
        // What the caller threw is carried to the test's own thread, which throws it; left on the caller's
        // thread it would end the test host.
        public static Exception? Exception(Action call)
        {
            try
            {
                call();
                return null;
            }
            catch (Exception failure)
            {
                return failure;
            }
        }
    }
}
