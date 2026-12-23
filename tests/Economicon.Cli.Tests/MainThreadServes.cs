// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;

namespace Economicon.Cli.Tests;

/// <summary>
/// The process main thread, lent to whatever serves while one body of work runs on a thread of its own. The
/// serves queue here and the main thread runs them one after another, which is what a shell does for a
/// program; a test runner never lends it, and nothing else may be lending it at the time.
/// </summary>
internal static class MainThreadServes
{
    private static readonly BlockingCollection<ServeOnTheMainThread> Waiting = [];

    /// <summary>How often the main thread looks up from waiting to see whether the work has ended.</summary>
    private static readonly TimeSpan GlanceUp = TimeSpan.FromMilliseconds(20);

    /// <summary>Whether a program has lent its main thread, so a serve must be queued rather than started.</summary>
    public static bool Lent { get; private set; }

    public static IServeThread Queue(Action serve) => new ServeOnTheMainThread(serve, Waiting.Add);

    /// <summary>
    /// Runs <paramref name="work"/> on a thread of its own, serving whatever it starts on this thread until
    /// it ends. Whatever the work threw is thrown here, so a program exits with a failing code.
    /// </summary>
    public static void Lend(Action work)
    {
        Lent = true;
        Exception? failed = null;
        var worker = new Thread(() =>
        {
            try
            {
                work();
            }
            catch (Exception thrown)
            {
                failed = thrown;
            }
        })
        {
            IsBackground = true,
            Name = "the work the main thread serves",
        };

        worker.Start();
        while (!worker.Join(TimeSpan.Zero))
        {
            if (Waiting.TryTake(out var serve, GlanceUp))
            {
                serve.RunHere();
            }
        }

        // A serve the work queued and never stopped would hold this thread for good, so only what is already
        // waiting is let go: a serve still queued when the work ended was never reached by its client.
        while (Waiting.TryTake(out var left))
        {
            left.Abandon();
        }

        Lent = false;
        if (failed is not null)
        {
            throw failed;
        }
    }
}
