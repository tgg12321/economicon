// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Host;

internal sealed partial class SimulationDriver
{
    private const int UsualTicksPerSecond = 20;

    private readonly AutoResetEvent _settled = new(false);
    private bool _settling;

    /// <summary>The speed last asked for, whether or not the simulation has come to it.</summary>
    internal int SpeedAsked { get; private set; } = UsualTicksPerSecond;

    /// <summary>
    /// Runs <paramref name="ticks"/> ticks and waits until they and everything queued before them are done and
    /// answered. False when that took longer than <paramref name="longest"/>.
    /// </summary>
    internal bool StepAndSettle(long ticks, TimeSpan longest)
    {
        CheckFault();
        if (ticks > 0)
        {
            QueueStep(ticks);
        }

        _settled.Reset();
        Volatile.Write(ref _settling, true);
        _wake.Set();
        var settled = _settled.WaitOne(longest);
        CheckFault();
        if (ticks > 0)
        {
            _ = TryReadStep(out _);
        }

        return settled;
    }

    private void Settled()
    {
        Volatile.Write(ref _settling, false);
        _settled.Set();
    }
}
