// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// A reader thread standing in for the frame: it takes whatever each hand-over holds whenever it looks,
/// releases it at once and never waits for the sim (design section 4.2). It stops when the test disposes
/// it, so a test that measures the sim thread has a real reader beside it throughout.
/// </summary>
internal sealed class PublicationReader : IDisposable
{
    private readonly PublicationHandover<PublishedPlace>[] _handovers;
    private readonly Thread _thread;

    private bool _taking = true;
    private int _takes;

    private PublicationReader(PublicationHandover<PublishedPlace>[] handovers)
    {
        _handovers = handovers;
        _thread = new Thread(this.TakeWhatIsThere) { IsBackground = true, Name = "publication reader" };
    }

    /// <summary>How many publications it has taken, which a test may read while it is still taking.</summary>
    internal int Takes => Volatile.Read(ref _takes);

    /// <summary>Starts a reader of <paramref name="handovers"/>, taking from each in turn.</summary>
    internal static PublicationReader Taking(params PublicationHandover<PublishedPlace>[] handovers)
    {
        var reader = new PublicationReader(handovers);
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
        var takes = 0;
        while (Volatile.Read(ref _taking))
        {
            foreach (var handover in _handovers)
            {
                if (!handover.TryTake(out _))
                {
                    continue;
                }

                // A plain store the test's thread reads with Volatile.Read, so the count crosses over
                // without this thread waiting on anything for it.
                Volatile.Write(ref _takes, ++takes);
                handover.Release();
            }
        }
    }
}
