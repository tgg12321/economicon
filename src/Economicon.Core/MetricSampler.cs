// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;

namespace Economicon.Core;

/// <summary>
/// Turns the values recorded on <c>System.Diagnostics.Metrics</c> instruments into one sample per tick per
/// series. It samples the instruments of the meters made through it and no others, so many samplers can run
/// in one process. One sampler is written by one thread.
/// </summary>
public sealed class MetricSampler : IDisposable
{
    private readonly MeterListener _listener = new();

    // In the order the instruments were created, so nothing depends on the order a dictionary would give.
    private readonly List<MetricSeries> _series = [];

    // A ring, one slot per tick, shared by every series: once full, each tick overwrites the oldest, so a long
    // run keeps its latest ticks in fixed memory.
    private readonly long[] _ticks;
    private int _next;
    private long _ticksSampled;

    public MetricSampler(int capacity)
    {
        _ticks = new long[capacity];
        _listener.InstrumentPublished = Publish;
        _listener.SetMeasurementEventCallback<long>(Record);
        _listener.Start();
    }

    public int SeriesCount => _series.Count;

    public int SampleCount => _ticksSampled < _ticks.Length ? (int)_ticksSampled : _ticks.Length;

    private int Oldest => _ticksSampled < _ticks.Length ? 0 : _next;

    /// <summary>A meter whose instruments this sampler samples.</summary>
    public Meter CreateMeter(string name) => new(new MeterOptions(name) { Scope = this });

    /// <summary>Closes <paramref name="tick"/>: every series gets its sample for it.</summary>
    public void Sample(long tick)
    {
        _ticks[_next] = tick;
        for (var i = 0; i < _series.Count; i++)
        {
            _series[i].Sample(_next);
        }

        _next = _next + 1 == _ticks.Length ? 0 : _next + 1;
        _ticksSampled++;
    }

    public string GetSeriesName(int series) => _series[series].Name;

    /// <summary>The tick of the sample at <paramref name="sample"/>, counted from the oldest one held.</summary>
    public long GetTick(int sample) => _ticks[SlotOf(sample)];

    public long GetValue(int series, int sample) => _series[series][SlotOf(sample)];

    public void Dispose() => _listener.Dispose();

    private int SlotOf(int sample) => (Oldest + sample) % _ticks.Length;

    private static void Record(
        Instrument instrument, long value, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state) =>
        ((MetricSeries)state!).Record(value);

    // A started listener is told of every instrument in the process. The meter's scope is what says an
    // instrument is this sampler's: two worlds load the same packs, so names cannot.
    private void Publish(Instrument instrument, MeterListener listener)
    {
        if (!ReferenceEquals(instrument.Meter.Scope, this))
        {
            return;
        }

        var series = new MetricSeries(instrument.Name, instrument is Counter<long>, _ticks.Length);
        _series.Add(series);
        listener.EnableMeasurementEvents(instrument, series);
    }
}
