// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// Cutting a series down to what a plot can show: the lowest and the highest point of every pixel column,
/// kept up to date as points arrive rather than recomputed from the ring.
/// </summary>
/// <remarks>
/// <para>
/// The history is cut into buckets of a whole number of ticks, anchored at tick zero rather than at the
/// edge of the window. A point therefore falls in the same bucket for as long as it is held, however far
/// the window has scrolled since, so appending a point touches one bucket instead of re-reading the
/// history, and the shape on screen scrolls sideways instead of shimmering as the grouping shifts under
/// it. Columns are cut from the bucket grid as well, so every bucket belongs to exactly one column and a
/// column's lowest and highest points are exactly the lowest and highest of the points it covers.
/// </para>
/// <para>
/// A bucket is as wide as the largest power of two that still fits a column, so between one and two
/// buckets fall in each column. Each one keeps the lowest and highest point it has been given, which is
/// exact while every point it was given is still held; once the ring drops a point, the bucket it was in
/// could be answering with a value that has gone, so the window starts at the first bucket after it. At
/// most one bucket - less than one pixel column - of the oldest history is left out that way.
/// </para>
/// <para>
/// A bucket that no tick fell in holds nothing, which is how a gap between ticks reaches the screen.
/// </para>
/// </remarks>
public sealed partial class ChartSeries
{
    // Wide enough for any plot on any display the engine supports, and small enough that twice it cannot
    // overflow the slot count below.
    private const int WidestPlot = 1 << 16;

    private const long NoBucket = long.MinValue;

    private Bucket[] _buckets;
    private int _plotColumns;
    private int _shift;
    private long _newestBucket = -1;
    private long _oldestWholeBucket;

    /// <summary>How many physical pixel columns the plot the series reduces to is wide.</summary>
    public int PlotColumns => _plotColumns;

    /// <summary>
    /// Cuts the history to a plot this wide from now on. Allocates when the new width needs more buckets,
    /// and reads the whole history once, so it belongs to a layout change and not to the frame path.
    /// </summary>
    /// <param name="plotColumns">How many physical pixel columns the plot is wide.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The count is zero or negative, or wider than any display the engine supports.
    /// </exception>
    public void Resize(int plotColumns)
    {
        ThrowIfNotAPlotWidth(plotColumns);
        if (plotColumns == _plotColumns)
        {
            return;
        }

        _plotColumns = plotColumns;
        RebuildTheBuckets();
    }

    /// <summary>
    /// Writes the points the plot shows, oldest first: the lowest and the highest point of each of its
    /// pixel columns, one point where a column's lowest and highest are the same point, and none where no
    /// point fell in the column. Answers how many it wrote, and counts them as
    /// <see cref="ChartSeriesReport.PointsDrawn"/>. Allocates nothing.
    /// </summary>
    /// <param name="into">
    /// Where to write them, which must hold two points for every column of the plot.
    /// </param>
    /// <exception cref="ArgumentException">There is no room for two points a column.</exception>
    public int Reduce(Span<ChartPoint> into)
    {
        if (into.Length < 2 * _plotColumns)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "A plot {0} columns wide draws up to {1} points and there is room for {2}.",
                    _plotColumns,
                    2 * _plotColumns,
                    into.Length),
                nameof(into));
        }

        _pointsRead = _pointsReadSinceReduction;
        _pointsReadSinceReduction = 0;
        _pointsDrawn = _count == 0 || _oldestWholeBucket > _newestBucket ? 0 : WriteTheColumns(into);
        return _pointsDrawn;
    }

    private int WriteTheColumns(Span<ChartPoint> into)
    {
        var buckets = _newestBucket - _oldestWholeBucket + 1;
        var written = 0;
        var column = -1;
        var lowest = default(ChartPoint);
        var highest = default(ChartPoint);
        for (var index = _oldestWholeBucket; index <= _newestBucket; index++)
        {
            ref var bucket = ref _buckets[(int)(index % _buckets.Length)];
            if (bucket.Index != index)
            {
                continue;
            }

            var itsColumn = (int)((index - _oldestWholeBucket) * _plotColumns / buckets);
            if (itsColumn == column)
            {
                if (bucket.Lowest.Value < lowest.Value)
                {
                    lowest = bucket.Lowest;
                }

                if (bucket.Highest.Value > highest.Value)
                {
                    highest = bucket.Highest;
                }

                continue;
            }

            if (column >= 0)
            {
                written += WriteColumn(into[written..], lowest, highest);
            }

            column = itsColumn;
            lowest = bucket.Lowest;
            highest = bucket.Highest;
        }

        if (column >= 0)
        {
            written += WriteColumn(into[written..], lowest, highest);
        }

        return written;
    }

    /// <summary>
    /// Which pixel column of the plot a point of the series falls in, so a chart draws a reduced point at
    /// the place its own tick gives it rather than at the middle of its column.
    /// </summary>
    /// <param name="tick">A tick between the oldest point held and the newest.</param>
    /// <exception cref="ArgumentOutOfRangeException">The series holds no point at or around that tick.</exception>
    public int ColumnOfTick(long tick)
    {
        if (_count == 0 || tick < OldestTick || tick > _newestTick)
        {
            throw new ArgumentOutOfRangeException(
                nameof(tick),
                tick,
                _count == 0
                    ? "The series holds no points."
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "The series holds ticks {0} to {1}.",
                        OldestTick,
                        _newestTick));
        }

        var buckets = _newestBucket - _oldestWholeBucket + 1;
        var column = ((tick >> _shift) - _oldestWholeBucket) * _plotColumns / buckets;
        return (int)Math.Clamp(column, 0, _plotColumns - 1);
    }

    private static int WriteColumn(Span<ChartPoint> into, ChartPoint lowest, ChartPoint highest)
    {
        if (lowest.Tick == highest.Tick)
        {
            into[0] = lowest;
            return 1;
        }

        into[0] = lowest.Tick < highest.Tick ? lowest : highest;
        into[1] = lowest.Tick < highest.Tick ? highest : lowest;
        return 2;
    }

    // Two for each column, because a bucket is between half a column and a whole one wide, and two more so
    // that a bucket index can never land on the slot of another bucket the window still holds.
    private static int SlotsFor(int plotColumns) => (2 * plotColumns) + 2;

    private static void ThrowIfNotAPlotWidth(int plotColumns)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(plotColumns);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(plotColumns, WidestPlot);
    }

    private void TakeInTheNewestPoint()
    {
        if (ShiftForTheWindow() != _shift)
        {
            RebuildTheBuckets();
            return;
        }

        var newest = _points[(int)((_appended - 1) % _points.Length)];
        UpdateTheBucketOf(newest);
        _newestBucket = newest.Tick >> _shift;
        FindTheOldestWholeBucket();
    }

    private void RebuildTheBuckets()
    {
        _shift = ShiftForTheWindow();
        var slots = SlotsFor(_plotColumns);
        if (_buckets.Length != slots)
        {
            _buckets = new Bucket[slots];
        }

        ForgetTheBuckets();
        for (var index = _appended - _count; index < _appended; index++)
        {
            UpdateTheBucketOf(PointAt(index));
        }

        _newestBucket = _count == 0 ? -1 : _newestTick >> _shift;
        FindTheOldestWholeBucket();
    }

    private void ForgetTheBuckets()
    {
        for (var slot = 0; slot < _buckets.Length; slot++)
        {
            _buckets[slot].Index = NoBucket;
        }
    }

    private void UpdateTheBucketOf(ChartPoint point)
    {
        var index = point.Tick >> _shift;
        ref var bucket = ref _buckets[(int)(index % _buckets.Length)];
        if (bucket.Index != index)
        {
            bucket.Index = index;
            bucket.Lowest = point;
            bucket.Highest = point;
            return;
        }

        if (point.Value < bucket.Lowest.Value)
        {
            bucket.Lowest = point;
        }

        if (point.Value > bucket.Highest.Value)
        {
            bucket.Highest = point;
        }
    }

    // The window starts at the first bucket that still holds every point it was given. A bucket a dropped
    // point was in could answer with a value the ring no longer has.
    private void FindTheOldestWholeBucket()
    {
        if (_count == 0)
        {
            _oldestWholeBucket = 0;
            return;
        }

        var oldest = OldestTick >> _shift;
        if (_droppedThrough >= 0)
        {
            oldest = Math.Max(oldest, (_droppedThrough >> _shift) + 1);
        }

        if (oldest > _newestBucket)
        {
            // Every point held is in the newest bucket and a point has left it, which only a plot one or
            // two pixels wide cuts the window coarsely enough to do. Read the bucket back from the ring.
            RebuildTheNewestBucket();
            oldest = _newestBucket;
        }

        _oldestWholeBucket = oldest;
    }

    private void RebuildTheNewestBucket()
    {
        _buckets[(int)(_newestBucket % _buckets.Length)].Index = NoBucket;
        for (var index = _appended - _count; index < _appended; index++)
        {
            var point = PointAt(index);
            if ((point.Tick >> _shift) == _newestBucket)
            {
                UpdateTheBucketOf(point);
            }
        }
    }

    // A bucket is the widest power of two that still fits in a column, so a column covers whole buckets
    // and never more than two of them.
    private int ShiftForTheWindow()
    {
        if (_count == 0)
        {
            return 0;
        }

        var span = _newestTick - OldestTick + 1;
        return BitOperations.Log2((ulong)Math.Max(1, span / _plotColumns));
    }

    [StructLayout(LayoutKind.Auto)]
    private struct Bucket
    {
        public long Index;
        public ChartPoint Lowest;
        public ChartPoint Highest;
    }
}
