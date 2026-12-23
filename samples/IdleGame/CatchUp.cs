// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// Catching the game up on the time it was away. A host that has just loaded a save knows how many ticks
/// the game missed and runs them here a slice at a time, so it stays answerable between slices and can say
/// how far it has got. It never runs a tick more than was missed, and because it only advances the world it
/// lands on the state playing those ticks live lands on.
/// </summary>
public sealed class CatchUp
{
    private readonly World _world;
    private readonly long _ticksMissed;
    private readonly int _ticksPerSlice;

    // What a run says about itself as it catches up, in the same series a watching agent reads the rest of
    // the game from: recorded before the tick they count, because a gauge is sampled as a tick closes and
    // the last tick of the last slice is the only place the finished count can be seen.
    private readonly Gauge<long> _ticksDoneSeries;
    private readonly Gauge<long> _slicesDoneSeries;

    private long _ticksDone;
    private int _slicesDone;

    /// <summary>
    /// A catch-up of <paramref name="ticksMissed"/> ticks of <paramref name="world"/>, run
    /// <paramref name="ticksPerSlice"/> ticks at a time.
    /// </summary>
    public CatchUp(World world, long ticksMissed, int ticksPerSlice)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentOutOfRangeException.ThrowIfNegative(ticksMissed);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ticksPerSlice);

        _world = world;
        _ticksMissed = ticksMissed;
        _ticksPerSlice = ticksPerSlice;

        var meter = world.Metrics.CreateMeter("idle");
        _ticksDoneSeries = meter.CreateGauge<long>("idle:catch-up.ticks-done");
        _slicesDoneSeries = meter.CreateGauge<long>("idle:catch-up.slices-done");
    }

    /// <summary>How far the catch-up has got, as it stands between slices.</summary>
    public CatchUpProgress Progress => new(_ticksDone, _ticksMissed, _slicesDone);

    /// <summary>
    /// Runs the next slice: the ticks it holds, or what is left of the missed ticks where that is fewer.
    /// Answers whether a tick is still missing, so a host runs slices until it answers false.
    /// </summary>
    public bool RunOneSlice()
    {
        var left = _ticksMissed - _ticksDone;
        if (left == 0)
        {
            return false;
        }

        var ticks = left < _ticksPerSlice ? left : _ticksPerSlice;
        _slicesDone++;
        for (var tick = 0L; tick < ticks; tick++)
        {
            _ticksDone++;
            _ticksDoneSeries.Record(_ticksDone);
            _slicesDoneSeries.Record(_slicesDone);
            _world.Advance();
        }

        return _ticksDone < _ticksMissed;
    }
}
