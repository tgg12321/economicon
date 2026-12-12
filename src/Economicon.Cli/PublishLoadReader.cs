// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The thread that stands in for the frame in <c>publish-load</c>: it takes whatever the hand-over holds
/// whenever it looks, releases it at once and never waits for the sim (design section 4.2). It runs
/// throughout a pass, so the sim thread the pass measures has a real reader beside it, and it stops when the
/// pass that made it is disposed.
/// </summary>
internal sealed class PublishLoadReader : IDisposable
{
    private readonly PublicationHandover<PublishLoadPlace> _handover;
    private readonly Thread _thread;

    private bool _taking = true;
    private long _takes;

    private PublishLoadReader(PublicationHandover<PublishLoadPlace> handover)
    {
        _handover = handover;
        _thread = new Thread(this.TakeWhatIsThere) { IsBackground = true, Name = "publish-load reader" };
    }

    /// <summary>How many publications it has taken, which the suite may read while it is still taking.</summary>
    internal long Takes => Volatile.Read(ref _takes);

    /// <summary>
    /// How many times the reader side blocked, spun or retried taking a publication: the frame's half of
    /// the promise, which is 0 (<see cref="PublicationHandover{T}.ReaderWaits"/>). The loop below adds none
    /// of its own: a take that finds nothing goes straight round again, and nothing in it ever blocks.
    /// </summary>
    internal long Waits => _handover.ReaderWaits;

    /// <summary>Starts a reader of <paramref name="handover"/>.</summary>
    internal static PublishLoadReader Taking(PublicationHandover<PublishLoadPlace> handover)
    {
        var reader = new PublishLoadReader(handover);
        reader._thread.Start();
        return reader;
    }

    public void Dispose()
    {
        Volatile.Write(ref _taking, false);
        _thread.Join();
    }

    private void TakeWhatIsThere()
    {
        var takes = 0L;
        while (Volatile.Read(ref _taking))
        {
            if (!_handover.TryTake(out _))
            {
                continue;
            }

            // A plain store the suite's thread reads with Volatile.Read, so the count crosses over without
            // this thread waiting on anything for it.
            Volatile.Write(ref _takes, ++takes);
            _handover.Release();
        }
    }
}
