// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.DevTools.Tests;

/// <summary>
/// Keeps a run's tick in flight for as long as a test looks at what the frame thread does meanwhile. The tick
/// waits rather than spins: on a machine with no core to spare, a spinning simulation thread was given the
/// frame's own core, and that pause read as the frame waiting (runs 51786950449 and 51796896200).
/// </summary>
internal sealed class TicksKeptInFlight : IDisposable
{
    private readonly ManualResetEventSlim _mayEnd = new(initialState: true);
    private readonly ManualResetEventSlim _oneIsWaiting = new(initialState: false);

    /// <summary>Keeps every tick the run starts from now on in flight until <see cref="LetThemEnd"/>.</summary>
    public void Keep()
    {
        _oneIsWaiting.Reset();
        _mayEnd.Reset();
    }

    /// <summary>Waits until a tick is really in flight, and answers whether one was within a minute.</summary>
    public bool UntilOneIsInFlight() => _oneIsWaiting.Wait(60_000);

    /// <summary>Lets the tick that is in flight end, and every one after it.</summary>
    public void LetThemEnd() => _mayEnd.Set();

    /// <summary>
    /// What a tick does before it ends. It gives up after five seconds, so a frame that waits on the tick is
    /// far over any frame budget and still comes back.
    /// </summary>
    public void WaitToEnd()
    {
        if (_mayEnd.IsSet)
        {
            return;
        }

        _oneIsWaiting.Set();
        _ = _mayEnd.Wait(5_000);
    }

    public void Dispose()
    {
        _mayEnd.Dispose();
        _oneIsWaiting.Dispose();
    }
}
