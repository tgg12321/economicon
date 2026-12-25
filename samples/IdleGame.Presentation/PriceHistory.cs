// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace IdleGame.Presentation;

/// <summary>
/// The price history a market screen plots: a chart series bound to the price the game publishes for the
/// good the screen shows. One publication records at most one point, and never a second for a tick the
/// series already holds, so the line is the game's own history and not the frame rate's.
/// </summary>
public sealed class PriceHistory
{
    /// <summary>
    /// How many publications the history keeps, which is how far back a screen can look: a thousand ticks of
    /// the game, which at its fastest is some minutes of play, and a point costs two numbers.
    /// </summary>
    public const int TicksKept = 1_024;

    /// <summary>
    /// How wide the plot is taken to be until a chart widget lays the series out and says: the fewest the
    /// reduction takes, because the width is the screen's to say and not this one's.
    /// </summary>
    private const int PlotColumnsUntilLaidOut = 2;

    private readonly ChartSeries _prices = new(TicksKept, PlotColumnsUntilLaidOut);

    private BoundValues<GameReadings>? _bound;

    /// <summary>The series a chart widget plots, which is where a screen adds it to its own chart.</summary>
    public ChartSeries Prices => _prices;

    /// <summary>How many of the game's publications the history holds a point of.</summary>
    public int PointsHeld => _prices.PointsHeld;

    /// <summary>
    /// Has the history follow the price <paramref name="readings"/> shows, found by the name the game's own
    /// view model gives it. Following again follows the readings handed over last.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="readings"/> is null.</exception>
    public void Follow(GameReadings readings)
    {
        ArgumentNullException.ThrowIfNull(readings);
        _bound = new BoundValues<GameReadings>(readings);
        _bound.Charts(_prices, nameof(GameReadings.ShownPrice), readings.FixedPoint);
    }

    /// <summary>
    /// Records the price the readings hold at <paramref name="tick"/> and answers whether that put a point in
    /// the series. A tick the series already holds records nothing, and so does a price that has not moved
    /// since the last point: this is what a frame calls with the tick of the publication it is drawing.
    /// </summary>
    /// <exception cref="InvalidOperationException">The history follows no readings yet.</exception>
    public bool Record(long tick)
    {
        if (_bound is null)
        {
            throw new InvalidOperationException(
                "The price history records nothing until it follows the game's readings; call Follow first.");
        }

        return _bound.Refresh(tick) > 0;
    }

    /// <summary>Copies the points the history holds, oldest first, and answers how many there were.</summary>
    public int CopyPointsTo(Span<ChartPoint> into) => _prices.CopyPointsTo(into);
}
