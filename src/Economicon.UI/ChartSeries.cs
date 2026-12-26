// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// The history one line of a chart draws: a ring of the newest points, each with the tick it came from,
/// reduced on demand to the few points a plot that many pixels wide can show.
/// </summary>
/// <remarks>
/// <para>
/// A chart's history lives here, on the presentation side, and never travels in a publication: a
/// publication is a whole copy, so sixteen lines of a hundred thousand points would be copied every tick
/// (work/m5-charts/questions.md, A1). A game appends the value of the property it charts from each
/// publication it reads, and one it skipped leaves no point, so at high speed a chart samples ticks
/// instead of recording every one of them. A game that wants every tick, or a history from before the
/// screen opened, hands one over with <see cref="Fill"/>.
/// </para>
/// <para>
/// A series is presentation state: it is never saved, hashed or sent to the simulation, so it starts
/// empty after a load unless the game fills it.
/// </para>
/// <para>
/// Nothing here touches the heap once the series is built, except <see cref="Resize"/>, which runs when a
/// layout changes and not on the frame path.
/// </para>
/// </remarks>
public sealed partial class ChartSeries
{
    private readonly ChartPoint[] _points;

    // How many points have ever been appended. The slot of the point at absolute index i is i % capacity,
    // so the ring needs no separate head: the oldest point held is at Next - PointsHeld.
    private long _appended;
    private int _count;
    private long _newestTick = -1;

    // The tick of the newest point that has left the ring, so that the reduction can tell which of its
    // buckets still hold every point they were built from (see ChartSeries.Reduction.cs).
    private long _droppedThrough = -1;

    private int _pointsReadSinceReduction;
    private int _pointsRead;
    private int _pointsDrawn;

    /// <summary>Builds a series that holds this many points and reduces to a plot this many pixels wide.</summary>
    /// <param name="capacity">
    /// How many of the newest points the ring holds. Appending past it drops the oldest point.
    /// </param>
    /// <param name="plotColumns">
    /// How many physical pixel columns the plot is wide. Reducing in pixels rather than logical units is
    /// what keeps the two-points-a-column limit true at a fractional display scale.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">Either count is zero or negative.</exception>
    public ChartSeries(int capacity, int plotColumns)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ThrowIfNotAPlotWidth(plotColumns);

        _points = new ChartPoint[capacity];
        _plotColumns = plotColumns;
        _buckets = new Bucket[SlotsFor(plotColumns)];
        ForgetTheBuckets();
    }

    /// <summary>How many of the newest points the ring holds.</summary>
    public int Capacity => _points.Length;

    /// <summary>How many points are in the ring now, never more than <see cref="Capacity"/>.</summary>
    public int PointsHeld => _count;

    /// <summary>What the series cost the last frame.</summary>
    public ChartSeriesReport Report => new(_count, _pointsRead, _pointsDrawn);

    /// <summary>
    /// Appends the value a publication carried at this tick, dropping the oldest point when the ring is
    /// full. Allocates nothing.
    /// </summary>
    /// <param name="tick">
    /// The tick the value was published at, which must be after the newest point's: a series records a
    /// value once, going forwards.
    /// </param>
    /// <param name="value">The value as published.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The tick is negative or not after the newest point's, or the value is not a finite number.
    /// </exception>
    public void Append(long tick, double value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        if (tick <= _newestTick)
        {
            throw new ArgumentOutOfRangeException(
                nameof(tick),
                tick,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "A series records a value once, going forwards: its newest point is at tick {0}.",
                    _newestTick));
        }

        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "A charted value is a finite number.");
        }

        Push(tick, value);
        TakeInTheNewestPoint();
    }

    /// <summary>
    /// Appends the value a publication carried, unless the series already holds that tick or a newer one,
    /// and answers whether it recorded a point. This is what a frame calls with the tick and the value of
    /// the publication it is drawing: a frame that reads the same publication again records nothing, and a
    /// publication the frame thread never saw leaves no point at all, so the ticks the points carry are the
    /// ones the screen really went through. Allocates nothing.
    /// </summary>
    /// <param name="tick">
    /// The tick the value was published at, which is the lease's tick: -1 until the world has published
    /// once, and that records nothing.
    /// </param>
    /// <param name="value">The value as published.</param>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a finite number.</exception>
    public bool AppendIfNewer(long tick, double value)
    {
        if (tick <= _newestTick)
        {
            return false;
        }

        // A tick past the newest point's is 0 or more, since a series with no points at all is at -1.
        this.Append(tick, value);
        return true;
    }

    /// <summary>
    /// Fills the ring from a history of the caller's own, replacing whatever it held: the newest
    /// <see cref="Capacity"/> points of the history, read in one pass.
    /// </summary>
    /// <param name="history">The points, oldest first, each at a tick after the one before it.</param>
    /// <exception cref="ArgumentException">Two points share a tick, or they are not in tick order.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A value is not a finite number. The series is left as it was, as it is for a history out of order.
    /// </exception>
    public void Fill(ReadOnlySpan<ChartPoint> history)
    {
        foreach (var point in history)
        {
            if (!double.IsFinite(point.Value))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(history),
                    point.Value,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "A charted value is a finite number, and the one at tick {0} is not.",
                        point.Tick));
            }
        }

        for (var i = 1; i < history.Length; i++)
        {
            if (history[i].Tick <= history[i - 1].Tick)
            {
                throw new ArgumentException(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "A history runs forwards in time: point {0} is at tick {1}, after tick {2}.",
                        i,
                        history[i].Tick,
                        history[i - 1].Tick),
                    nameof(history));
            }
        }

        _appended = 0;
        _count = 0;
        _newestTick = -1;
        _droppedThrough = -1;
        foreach (var point in history)
        {
            Push(point.Tick, point.Value);
        }

        RebuildTheBuckets();
    }

    /// <summary>Copies the points held, oldest first, and answers how many there were.</summary>
    /// <param name="into">
    /// Where to copy them, which must hold <see cref="PointsHeld"/> points. The tooltip and a game reading
    /// its own history want the points as published, not the reduced ones.
    /// </param>
    /// <exception cref="ArgumentException">There is no room for the points held.</exception>
    public int CopyPointsTo(Span<ChartPoint> into)
    {
        if (into.Length < _count)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The series holds {0} points and there is room for {1}.",
                    _count,
                    into.Length),
                nameof(into));
        }

        var oldest = _appended - _count;
        for (var i = 0; i < _count; i++)
        {
            into[i] = _points[(int)((oldest + i) % _points.Length)];
        }

        return _count;
    }

    /// <summary>
    /// The point of this series whose tick is nearest <paramref name="tick"/>, which is the point the
    /// pointer is over when it hovers a chart, and whether the series holds any point at all. Two points
    /// equally near leave the newer one the answer: a reading the screen has just taken is the one a player
    /// following a line is reading. Allocates nothing, and reads about as many points as the history is deep
    /// in twos, not the whole of it.
    /// </summary>
    /// <param name="tick">The tick to look around, which is a tick and so never negative.</param>
    /// <param name="point">The point nearest it, or nothing where the series holds none.</param>
    /// <exception cref="ArgumentOutOfRangeException">The tick is negative.</exception>
    public bool NearestTo(long tick, out ChartPoint point)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);

        if (_count == 0)
        {
            point = default;
            return false;
        }

        // The ring holds its points in tick order, so the first point at or after the tick is found by
        // halving the history rather than by walking it.
        var oldest = _appended - _count;
        var low = 0;
        var high = _count - 1;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (PointHeldAt(oldest + middle).Tick < tick)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        var at = PointHeldAt(oldest + low);
        if (low > 0)
        {
            var before = PointHeldAt(oldest + low - 1);
            if (tick - before.Tick < at.Tick - tick)
            {
                at = before;
            }
        }

        point = at;
        return true;
    }

    private void Push(long tick, double value)
    {
        var slot = (int)(_appended % _points.Length);
        if (_count == _points.Length)
        {
            _droppedThrough = _points[slot].Tick;
            _pointsReadSinceReduction++;
        }
        else
        {
            _count++;
        }

        _points[slot] = new ChartPoint(tick, value);
        _appended++;
        _newestTick = tick;
        _pointsReadSinceReduction++;
    }

    private ChartPoint PointAt(long absoluteIndex)
    {
        _pointsReadSinceReduction++;
        return PointHeldAt(absoluteIndex);
    }

    // The reduction counts the points it reads to report what a frame of the chart cost; the search for the
    // point under the pointer is no part of that frame's reduction, so it reads the ring without counting.
    private ChartPoint PointHeldAt(long absoluteIndex) => _points[(int)(absoluteIndex % _points.Length)];

    private long OldestTick => _points[(int)((_appended - _count) % _points.Length)].Tick;
}
