// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;

namespace Economicon.Core;

/// <summary>
/// Turns the values recorded on <c>System.Diagnostics.Metrics</c> instruments into samples, one per series
/// for every <c>ticksPerSample</c> ticks. Between samples a value only changes its series' own field, so a
/// change costs the instrument's call and nothing more, and a tick that publishes nothing costs a count
/// (work/m1-jobs/progress.md, T7). It samples the instruments of the meters made through it and no others, so
/// many samplers can run in one process. One sampler is written by one thread.
/// </summary>
public sealed class MetricSampler : IDisposable
{
    private readonly MeterListener _listener = new();

    // The runtime keeps every meter in a process-wide list until it is disposed, so the sampler disposes the
    // ones it made: a process that makes and drops many samplers must not keep their instruments.
    private readonly List<Meter> _meters = [];

    // In the order the instruments were created, so nothing depends on the order a dictionary would give.
    private readonly List<MetricSeries> _series = [];

    // A ring, one slot per tick, shared by every series: once full, each tick overwrites the oldest, so a long
    // run keeps its latest ticks in fixed memory.
    private readonly long[] _ticks;
    private int _next;
    private long _ticksSampled;

    private readonly int _ticksPerSample;
    private int _ticksSinceASample;

    /// <summary>A sampler that takes a sample at the end of every tick.</summary>
    public MetricSampler(int capacity)
        : this(capacity, ticksPerSample: 1)
    {
    }

    /// <summary>
    /// A sampler that holds its latest <paramref name="capacity"/> samples and takes one at the end of every
    /// <paramref name="ticksPerSample"/> ticks: a counter's sample is what those ticks added, a gauge's the
    /// last value recorded in or before them.
    /// </summary>
    public MetricSampler(int capacity, int ticksPerSample)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ticksPerSample);

        _ticksPerSample = ticksPerSample;
        _ticks = new long[capacity];
        _listener.InstrumentPublished = Publish;
        _listener.SetMeasurementEventCallback<long>(Record);
        _listener.Start();
    }

    public int SeriesCount => _series.Count;

    public int SampleCount => _ticksSampled < _ticks.Length ? (int)_ticksSampled : _ticks.Length;

    private int Oldest => _ticksSampled < _ticks.Length ? 0 : _next;

    /// <summary>A meter whose instruments this sampler samples.</summary>
    public Meter CreateMeter(string name)
    {
        var meter = new Meter(new MeterOptions(name) { Scope = this });
        _meters.Add(meter);
        return meter;
    }

    /// <summary>
    /// Closes <paramref name="tick"/>. When it is the last of <c>ticksPerSample</c> ticks, counted from the
    /// sample before, every series gets its sample, which carries this tick's number.
    /// </summary>
    public void EndTick(long tick)
    {
        _ticksSinceASample++;
        if (_ticksSinceASample < _ticksPerSample)
        {
            return;
        }

        _ticksSinceASample = 0;
        _ticks[_next] = tick;
        for (var i = 0; i < _series.Count; i++)
        {
            _series[i].Sample(_next);
        }

        _next = _next + 1 == _ticks.Length ? 0 : _next + 1;
        _ticksSampled++;
    }

    public string GetSeriesName(int series) => SeriesAt(series).Name;

    /// <summary>The tick of the sample at <paramref name="sample"/>, counted from the oldest one held.</summary>
    public long GetTick(int sample) => _ticks[SlotOf(sample)];

    public long GetValue(int series, int sample) => SeriesAt(series)[SlotOf(sample)];

    public void Dispose()
    {
        _listener.Dispose();
        foreach (var meter in _meters)
        {
            meter.Dispose();
        }
    }

    private MetricSeries SeriesAt(int series)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(series);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(series, _series.Count);

        return _series[series];
    }

    private int SlotOf(int sample)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sample);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sample, SampleCount);

        return (Oldest + sample) % _ticks.Length;
    }

    private static void Record(
        Instrument instrument, long value, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
    {
        // A series is one instrument: folding tagged values into it would hide them.
        if (!tags.IsEmpty)
        {
            throw new NotSupportedException($"Metric '{instrument.Name}' was recorded with tags; a series has none.");
        }

        ((MetricSeries)state!).Record(value);
    }

    // A started listener is told of every instrument in the process. The meter's scope is what says an
    // instrument is this sampler's: two worlds load the same packs, so names cannot.
    private void Publish(Instrument instrument, MeterListener listener)
    {
        if (!ReferenceEquals(instrument.Meter.Scope, this))
        {
            return;
        }

        var series = CreateSeries(instrument);
        _series.Add(series);
        listener.EnableMeasurementEvents(instrument, series);
    }

    // What it throws comes out of the caller's own CreateCounter or CreateGauge call: a metric that would
    // never appear in the output fails where it is made instead of being silently left out.
    private MetricSeries CreateSeries(Instrument instrument)
    {
        var metric = $"Metric '{instrument.Name}' (meter '{instrument.Meter.Name}')";
        // The one rule the engine has for a name a pack brings (NamespacedId): a series is named as every
        // other part of a pack is, and the reason says what is wrong with the name the caller chose.
        var reason = NamespacedId.ReasonItIsNotAnId(instrument.Name);
        if (reason is not null)
        {
            throw new ArgumentException($"{metric} must be named 'pack:name': {reason}.", nameof(instrument));
        }

        if (HasSeries(instrument.Name))
        {
            throw new ArgumentException($"{metric} is already a series of this sampler.", nameof(instrument));
        }

        return instrument switch
        {
            Counter<long> => new MetricSeries(instrument.Name, isCounter: true, _ticks.Length),
            Gauge<long> => new MetricSeries(instrument.Name, isCounter: false, _ticks.Length),
            _ => throw new NotSupportedException(
                $"{metric} is not a Counter<long> or a Gauge<long>; nothing else is sampled."),
        };
    }

    private bool HasSeries(string name)
    {
        for (var i = 0; i < _series.Count; i++)
        {
            if (string.Equals(_series[i].Name, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
