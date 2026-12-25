// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.Metrics;

namespace Economicon.Core;

/// <summary>
/// Turns the values recorded on <c>System.Diagnostics.Metrics</c> instruments into samples, one per series
/// for every <c>ticksPerSample</c> ticks. Between samples a value only changes its series' own field, so a
/// change costs the instrument's call and nothing more, and a tick that publishes nothing costs a count
/// (work/m1-jobs/progress.md, T7). It samples the instruments of the meters made through it and no others, so
/// many samplers can run in one process. One sampler is written by one thread.
///
/// <para>A series' latest samples are one sample a point; its older ones are merged into the levels above,
/// each point of which keeps the least, greatest and average of ten points of the level below and the ticks
/// they span. A series therefore costs the same memory after a million samples as after a thousand
/// (<see cref="LevelCount"/>).</para>
/// </summary>
public sealed class MetricSampler : IDisposable
{
    // How many points of a level merge into one of the level above, and how many merged levels there are.
    // Ten and three, the finest level's capacity at every level: a series' oldest points then cover a
    // thousand samples each and reach back more than a thousand times the samples the finest level holds,
    // for the memory of four of it (progress.md, T1).
    private const int PointsMerged = 10;
    private const int MergedLevels = 3;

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

    // The merged levels above the samples. A level's points are the same ticks for every series and close at
    // the same samples, so the spans and the ring bookkeeping are the sampler's; the values are each series'.
    private readonly MergedTicks[] _spans = new MergedTicks[MergedLevels];
    private readonly long[] _pointsClosed = new long[MergedLevels];
    private readonly int[] _nextPoint = new int[MergedLevels];
    private readonly int[] _closingSlots = new int[MergedLevels];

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
        for (var level = 0; level < _spans.Length; level++)
        {
            _spans[level] = new MergedTicks(capacity);
        }

        _listener.InstrumentPublished = Publish;
        _listener.SetMeasurementEventCallback<long>(Record);
        _listener.Start();
    }

    public int SeriesCount => _series.Count;

    public int SampleCount => _ticksSampled < _ticks.Length ? (int)_ticksSampled : _ticks.Length;

    /// <summary>
    /// How many levels of points a series holds. Level 0 is the samples themselves, one a sample, and each
    /// level above it merges ten points of the level below into one, so a point of level 1 covers ten
    /// samples, one of level 2 a hundred and one of level 3 a thousand. Every level holds as many points as
    /// the sampler's capacity, so a series costs the same memory however long the run.
    /// </summary>
    public int LevelCount => _spans.Length + 1;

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

        var levelsClosing = LevelsClosing(_ticksSampled + 1);
        for (var level = 0; level < levelsClosing; level++)
        {
            _closingSlots[level] = _nextPoint[level];
            _nextPoint[level] = _nextPoint[level] + 1 == _ticks.Length ? 0 : _nextPoint[level] + 1;
            _pointsClosed[level]++;
        }

        _spans[0].Fold(tick, tick);
        for (var level = 0; level < levelsClosing; level++)
        {
            var (firstTick, lastTick) = _spans[level].Close(_closingSlots[level]);
            if (level + 1 < _spans.Length)
            {
                _spans[level + 1].Fold(firstTick, lastTick);
            }
        }

        for (var i = 0; i < _series.Count; i++)
        {
            _series[i].Sample(_next, levelsClosing, _closingSlots);
        }

        _next = _next + 1 == _ticks.Length ? 0 : _next + 1;
        _ticksSampled++;
    }

    /// <summary>How many points of the series <paramref name="level"/> holds, the oldest first.</summary>
    public int SampleCountAt(int level)
    {
        RefuseALevelItHasNot(level);

        if (level == 0)
        {
            return SampleCount;
        }

        var closed = _pointsClosed[level - 1];
        return closed < _ticks.Length ? (int)closed : _ticks.Length;
    }

    /// <summary>
    /// The point at <paramref name="sample"/> of <paramref name="level"/>, counted from the oldest point
    /// that level holds: the ticks it spans and the least, greatest and average value sampled over them.
    /// </summary>
    public MergedSample GetSampleAt(int level, int series, int sample)
    {
        var held = SampleCountAt(level);
        var values = SeriesAt(series);
        ArgumentOutOfRangeException.ThrowIfNegative(sample);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sample, held);

        if (level == 0)
        {
            var slot = SlotOf(sample);
            var value = values[slot];
            return new MergedSample(_ticks[slot], _ticks[slot], value, value, value);
        }

        var merged = level - 1;
        var point = PointSlotOf(merged, sample);
        var (firstTick, lastTick) = _spans[merged].At(point);
        var (least, greatest, sum) = values.MergedAt(merged, point);
        // The average of values that each fit in a long fits in one too, however wide their sum is.
        return new MergedSample(firstTick, lastTick, least, greatest, (long)(sum / SamplesPerPoint(level)));
    }

    /// <summary>
    /// How many samples a series' whole history holds: the samples themselves, and from every merged level
    /// above them the points older than the level below it reaches back to. A walk over the history reads
    /// each tick the sampler still knows of at most once, so a reader of one page after another sees the
    /// series from its oldest merged point to its latest sample.
    /// </summary>
    public int HistoryLength
    {
        get
        {
            Span<int> points = stackalloc int[MergedLevels + 1];

            return TheHistoryLength(points);
        }
    }

    /// <summary>
    /// The sample at <paramref name="sample"/> of a series' whole history, oldest first: the coarsest
    /// level's oldest points come first, then each finer level's, and the series' own samples last. Where a
    /// level's oldest point is not as old as the level above it reaches, the ticks between them are in no
    /// sample of the history, which the spans of the two samples either side of the gap say.
    /// </summary>
    public MergedSample GetHistoryAt(int series, int sample)
    {
        Span<int> points = stackalloc int[MergedLevels + 1];
        var length = TheHistoryLength(points);
        ArgumentOutOfRangeException.ThrowIfNegative(sample);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sample, length);

        var left = sample;
        for (var level = MergedLevels; level > 0; level--)
        {
            if (left < points[level])
            {
                return GetSampleAt(level, series, left);
            }

            left -= points[level];
        }

        return GetSampleAt(level: 0, series, left);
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

    // How many samples of each level a history reads, and how many in all. Level 0 reads every sample held;
    // a level above it reads only the points that end before the level below reaches back to, so the
    // history covers a tick at most once. A level's points run oldest first and so do the ticks they
    // cover, so the points a history reads are the oldest of them.
    private int TheHistoryLength(Span<int> points)
    {
        points[0] = SampleCount;
        var reachesBackTo = SampleCount > 0 ? GetTick(0) : long.MaxValue;
        var length = points[0];
        for (var level = 1; level < points.Length; level++)
        {
            var older = PointsEndingBefore(level - 1, reachesBackTo);
            points[level] = older;
            length += older;
            if (older > 0)
            {
                reachesBackTo = _spans[level - 1].At(PointSlotOf(level - 1, 0)).FirstTick;
            }
        }

        return length;
    }

    // How many of a merged level's points end before a tick, found by halving: the level's points run
    // oldest first, so the ones that end before it are the first of them.
    private int PointsEndingBefore(int merged, long tick)
    {
        var low = 0;
        var high = SampleCountAt(merged + 1);
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (_spans[merged].At(PointSlotOf(merged, middle)).LastTick < tick)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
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

    // Level 1 closes a point every ten samples, level 2 every hundred and level 3 every thousand, so the
    // levels closing at a sample are as many times as ten divides the number of samples taken, at most all
    // of them. They close from the finest up: each hands its point to the level above.
    private static int LevelsClosing(long samplesTaken)
    {
        var closing = 0;
        while (closing < MergedLevels && samplesTaken % PointsMerged == 0)
        {
            samplesTaken /= PointsMerged;
            closing++;
        }

        return closing;
    }

    private static long SamplesPerPoint(int level)
    {
        var samples = 1L;
        for (var merged = 0; merged < level; merged++)
        {
            samples *= PointsMerged;
        }

        return samples;
    }

    private void RefuseALevelItHasNot(int level)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(level, LevelCount);
    }

    private int PointSlotOf(int merged, int sample)
    {
        var oldest = _pointsClosed[merged] < _ticks.Length ? 0 : _nextPoint[merged];
        return (oldest + sample) % _ticks.Length;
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
            Counter<long> => new MetricSeries(instrument.Name, isCounter: true, _ticks.Length, MergedLevels),
            Gauge<long> => new MetricSeries(instrument.Name, isCounter: false, _ticks.Length, MergedLevels),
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
