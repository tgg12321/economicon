// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using Economicon.Render;
using Economicon.UI;

namespace TestMod.Presentation;

/// <summary>
/// The state behind the mod's own line (design principle 3): how warm each cell of the workshop floor has
/// grown, drawn as one bare line across its widget with no axis and no label on it, which is not a chart the
/// engine builds. <see cref="WarmthSparkType"/> draws it. The spark reaches the draw list's line through the
/// engine's public API alone, so a line the engine's own widgets can draw but a mod cannot does not exist.
/// </summary>
public sealed class WarmthSpark
{
    /// <summary>A line needs both of its ends, so one reading is nothing to draw.</summary>
    private const int FewestDrawn = 2;

    private readonly long[] _warmths;
    private readonly Vector2[] _points;

    private int _held;

    /// <summary>
    /// A spark with room for <paramref name="cells"/> readings, drawing its line <paramref name="width"/>
    /// pixels wide. Both are the mod's own numbers, handed in rather than written into the widget kind, so
    /// the mod's content holds them (moddability rule).
    /// </summary>
    public WarmthSpark(int cells, float width)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, FewestDrawn);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);

        _warmths = new long[cells];
        _points = new Vector2[cells];
        Width = width;
    }

    /// <summary>What the spark's line is painted, alpha premultiplied as the draw list takes it.</summary>
    public static Rgba Line => new(80, 200, 255, 255);

    /// <summary>What the spark is painted behind its line.</summary>
    public static Rgba Backing => new(16, 16, 16, 255);

    /// <summary>How wide the line is drawn, in pixels of the target.</summary>
    internal float Width { get; }

    /// <summary>How many readings the spark now holds.</summary>
    internal int Held => _held;

    /// <summary>Whether there is a line to draw at all, which two readings are the fewest for.</summary>
    internal bool HasALine => _held >= FewestDrawn;

    /// <summary>
    /// Shows these warmths, a cell of the floor each, in floor order. Copied in, so the caller's buffer is
    /// its own and nothing is allocated however many frames the spark is drawn for.
    /// </summary>
    /// <exception cref="ArgumentException">More readings than the spark was built for.</exception>
    public void Show(ReadOnlySpan<long> warmths)
    {
        if (warmths.Length > _warmths.Length)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "This spark was built for {0} cells of floor and was shown {1} readings.",
                    _warmths.Length,
                    warmths.Length),
                nameof(warmths));
        }

        warmths.CopyTo(_warmths);
        _held = warmths.Length;
    }

    /// <summary>
    /// Where the line goes inside <paramref name="box"/>, the widget's own rectangle in pixels: the readings
    /// spread evenly across it, the coldest on its bottom row of pixels and the warmest on its top, and a
    /// floor of one warmth throughout flat across its middle. Written into the spark's own buffer, so
    /// drawing a frame of it allocates nothing.
    /// </summary>
    internal ReadOnlySpan<Vector2> PointsIn(LaidOutRect box)
    {
        var lowest = long.MaxValue;
        var highest = long.MinValue;
        for (var cell = 0; cell < _held; cell++)
        {
            lowest = Math.Min(lowest, _warmths[cell]);
            highest = Math.Max(highest, _warmths[cell]);
        }

        var middle = box.Y + ((box.Height - 1) / 2f);
        var lastColumn = box.Width - 1;
        var lastRow = box.Height - 1;

        // In double, as the engine's own plot maps its values: a warmth either side of a long's range would
        // overflow the subtraction, and the pixel it lands on is a float in the end whatever it is read in.
        var span = (double)highest - lowest;
        for (var cell = 0; cell < _held; cell++)
        {
            var y = span == 0
                ? middle
                : (float)(box.Y + (lastRow * (highest - (double)_warmths[cell]) / span));
            _points[cell] = new Vector2(box.X + ((cell * lastColumn) / (float)(_held - 1)), y);
        }

        return _points.AsSpan(0, _held);
    }
}
