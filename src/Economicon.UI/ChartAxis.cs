// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// A chart's value axis: the round values its ticks fall on, and the step from a value to the pixel of the
/// plot it is drawn at.
/// </summary>
/// <remarks>
/// <para>
/// A tick is a whole multiple of one step, and a step is 1, 2 or 5 times a power of ten, which is what every
/// charting library converges on because those are the values a reader adds up in their head. The range is
/// rounded outwards to whole steps, so the lowest and the highest tick sit on the plot's two edges and the
/// axis never ends on a number like 37.
/// </para>
/// <para>
/// The step is kept as its mantissa and its power of ten rather than as the double it comes to, because a
/// power of ten below zero is not a double: a tick computed as 2 x 0.1 and one computed as 0.2 need not be
/// the same number. Every tick is the whole multiple of the mantissa divided by the exact power of ten, so a
/// tick's value is the nearest double to the value it means, on every machine, and its label is the digits
/// that value really has.
/// </para>
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct ChartAxis
{
    /// <summary>The fewest and most ticks an axis will aim for.</summary>
    /// <remarks>
    /// The caller asks for a number because only it knows how much room a tick has: the same plot in pixels
    /// is half the plot on a display that scales by two.
    /// </remarks>
    public const int SmallestTargetTicks = 2;

    /// <inheritdoc cref="SmallestTargetTicks"/>
    public const int LargestTargetTicks = 50;

    /// <summary>
    /// The most ticks any axis can come to, so a chart can size a buffer once. Rounding the range outwards
    /// adds at most one step at each end, and a step is never smaller than the range divided by one less
    /// than the target.
    /// </summary>
    public const int LargestTickCount = LargestTargetTicks + 2;

    /// <summary>
    /// The largest value an axis will label. Beyond this a label is more digits than a reader can take in,
    /// and the whole numbers a chart of money or goods reaches stay far below it.
    /// </summary>
    public const double LargestValue = 1e21;

    // Powers of ten a double holds exactly. 10^22 is the last of them; past that a power of ten is already
    // rounded, so a tick divided by one would not be the nearest double to the value it means.
    private const int LargestExponent = 22;

    // A tick's index times its mantissa must stay a whole number a double holds exactly, which is what bounds
    // how narrow a range around a large value can be: the index is the value divided by the step.
    private const long LargestTickIndex = (1L << 53) / 5;

    private readonly int _mantissa;
    private readonly int _exponent;
    private readonly long _lowestIndex;

    private ChartAxis(
        int mantissa, int exponent, long lowestIndex, int tickCount, int plotPixels, AxisDirection direction)
    {
        _mantissa = mantissa;
        _exponent = exponent;
        _lowestIndex = lowestIndex;
        TickCount = tickCount;
        PlotPixels = plotPixels;
        Direction = direction;

        // Kept rather than worked out where they are read: a chart asks for both ends for every point it draws
        // (PixelOf), and working one out multiplies up its power of ten and divides by it.
        Lowest = ValueOfIndex(lowestIndex);
        Highest = ValueOfIndex(lowestIndex + tickCount - 1);
    }

    /// <summary>How many pixels of the plot the axis spans.</summary>
    public int PlotPixels { get; }

    /// <summary>Which way the axis runs across the plot.</summary>
    public AxisDirection Direction { get; }

    /// <summary>How many ticks the axis has, the lowest and the highest among them.</summary>
    public int TickCount { get; }

    /// <summary>The value of the lowest tick, which is on the plot's edge.</summary>
    public double Lowest { get; }

    /// <summary>The value of the highest tick, which is on the plot's other edge.</summary>
    public double Highest { get; }

    /// <summary>The value between one tick and the next: 1, 2 or 5 times a power of ten.</summary>
    public double Step => ValueOfIndex(1);

    /// <summary>
    /// Answers an axis covering this range of values over this many pixels of plot, with its ticks on round
    /// values at or outside both ends of the range.
    /// </summary>
    /// <param name="lowest">The lowest value to show.</param>
    /// <param name="highest">The highest value to show, at or above <paramref name="lowest"/>.</param>
    /// <param name="plotPixels">How many pixels of plot the axis spans, 2 or more.</param>
    /// <param name="direction">Which way the axis runs.</param>
    /// <param name="targetTicks">
    /// About how many ticks to aim for, between <see cref="SmallestTargetTicks"/> and
    /// <see cref="LargestTargetTicks"/>. Rounding the range outwards may give one or two more.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// An end of the range is not a number, is beyond <see cref="LargestValue"/>, or is below
    /// <paramref name="lowest"/>; the plot is under two pixels; the target is outside its range; or the
    /// range is so narrow beside its own magnitude that a double has no digits left to tell its ticks apart.
    /// </exception>
    public static ChartAxis Of(
        double lowest, double highest, int plotPixels, AxisDirection direction, int targetTicks)
    {
        ThrowIfNotAValueAnAxisShows(lowest, nameof(lowest));
        ThrowIfNotAValueAnAxisShows(highest, nameof(highest));
        ArgumentOutOfRangeException.ThrowIfLessThan(highest, lowest, nameof(highest));
        ArgumentOutOfRangeException.ThrowIfLessThan(plotPixels, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(targetTicks, SmallestTargetTicks);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(targetTicks, LargestTargetTicks);

        if (highest == lowest)
        {
            // A series that has never changed still needs an axis. Widening by the roundest step the value
            // itself is big enough for puts the value inside the plot with round ticks either side of it.
            var width = highest == 0 ? 1 : StepAtOrBelow(Math.Abs(highest));
            lowest -= width;
            highest += width;
        }

        var (mantissa, exponent) = StepAtOrAbove((highest - lowest) / (targetTicks - 1));
        var lowestIndex = IndexAtOrBelow(lowest, mantissa, exponent);
        var highestIndex = IndexAtOrAbove(highest, mantissa, exponent);
        ThrowIfTooNarrowForItsOwnMagnitude(lowest, highest, lowestIndex, highestIndex);

        return new ChartAxis(
            mantissa, exponent, lowestIndex, (int)(highestIndex - lowestIndex + 1), plotPixels, direction);
    }

    /// <summary>Answers the value of a tick, counting from the lowest.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The axis has no tick of that number.</exception>
    public double ValueOfTick(int tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(tick, TickCount);

        return ValueOfIndex(_lowestIndex + tick);
    }

    /// <summary>
    /// Answers how far into the plot a value is drawn, in pixels from its left edge for an axis that runs
    /// <see cref="AxisDirection.Across"/> and from its top edge for one that runs <see cref="AxisDirection.Up"/>.
    /// A value outside the axis's range is drawn on the edge it passed, so nothing a chart hands this ever
    /// lands outside the plot.
    /// </summary>
    public int PixelOf(double value)
    {
        var fraction = Math.Clamp((value - Lowest) / (Highest - Lowest), 0, 1);
        var along = (int)Math.Round(fraction * (PlotPixels - 1), MidpointRounding.AwayFromZero);
        return Direction == AxisDirection.Up ? PlotPixels - 1 - along : along;
    }

    /// <summary>
    /// Answers the value a pixel of the plot stands for, which is what the pointer is over when it hovers
    /// there.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The pixel is outside the plot.</exception>
    public double ValueAt(int pixel)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pixel);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pixel, PlotPixels);

        var along = Direction == AxisDirection.Up ? PlotPixels - 1 - pixel : pixel;
        return Lowest + ((Highest - Lowest) * along / (PlotPixels - 1));
    }

    private double ValueOfIndex(long index) => ValueOf(index, _mantissa, _exponent);

    // A tick is the whole multiple of its mantissa taken to its power of ten, never a multiple of the step
    // as a double: dividing by an exact power of ten rounds once, to the nearest double the value has, and
    // multiplying a rounded step would round twice.
    private static double ValueOf(long index, int mantissa, int exponent) => exponent >= 0
        ? index * mantissa * TenToThe(exponent)
        : index * mantissa / TenToThe(-exponent);

    // Built by multiplying rather than kept in a table or taken from Math.Pow, whose result is not promised
    // to be the same on every platform: the product of exact tens is exact to 10^22, which is where the
    // exponents an axis takes stop.
    private static double TenToThe(int exponent)
    {
        var power = 1d;
        for (var step = 0; step < Math.Abs(exponent); step++)
        {
            power *= 10;
        }

        return exponent >= 0 ? power : 1 / power;
    }

    /// <summary>The roundest step that is no larger than a magnitude: 5, 2 or 1 times a power of ten.</summary>
    private static double StepAtOrBelow(double magnitude)
    {
        var unit = TenToThe(ExponentAtOrBelow(magnitude));
        if (5 * unit <= magnitude)
        {
            return 5 * unit;
        }

        return 2 * unit <= magnitude ? 2 * unit : unit;
    }

    /// <summary>
    /// The roundest step that is no smaller than a raw step, as its mantissa and power of ten: 1, 2 or 5
    /// times a power of ten, which is what every charting library settles on, because those are the values a
    /// reader counts in. D3 puts the same rule as "each value is a power of ten multiplied by 1, 2 or 5".
    /// </summary>
    private static (int Mantissa, int Exponent) StepAtOrAbove(double raw)
    {
        var exponent = ExponentAtOrBelow(raw);
        var unit = TenToThe(exponent);
        if (unit >= raw)
        {
            return (1, exponent);
        }

        if (2 * unit >= raw)
        {
            return (2, exponent);
        }

        return 5 * unit >= raw ? (5, exponent) : (1, exponent + 1);
    }

    /// <summary>The largest power of ten that is no larger than a magnitude.</summary>
    private static int ExponentAtOrBelow(double magnitude)
    {
        var exponent = 0;
        while (exponent < LargestExponent && TenToThe(exponent + 1) <= magnitude)
        {
            exponent++;
        }

        while (exponent > -LargestExponent && TenToThe(exponent) > magnitude)
        {
            exponent--;
        }

        return exponent;
    }

    // Math.Floor of the quotient can land a step out when neither the value nor the step is an exact double,
    // so the index it gives is corrected against the tick values themselves, which are what a chart draws.
    private static long IndexAtOrBelow(double value, int mantissa, int exponent)
    {
        var index = (long)Math.Floor(value / (mantissa * TenToThe(exponent)));
        if (ValueOf(index + 1, mantissa, exponent) <= value)
        {
            return index + 1;
        }

        return ValueOf(index, mantissa, exponent) > value ? index - 1 : index;
    }

    /// <inheritdoc cref="IndexAtOrBelow"/>
    private static long IndexAtOrAbove(double value, int mantissa, int exponent)
    {
        var index = (long)Math.Ceiling(value / (mantissa * TenToThe(exponent)));
        if (ValueOf(index - 1, mantissa, exponent) >= value)
        {
            return index - 1;
        }

        return ValueOf(index, mantissa, exponent) < value ? index + 1 : index;
    }

    private static void ThrowIfNotAValueAnAxisShows(double value, string name)
    {
        if (!double.IsFinite(value) || Math.Abs(value) > LargestValue)
        {
            throw new ArgumentOutOfRangeException(
                name,
                value,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "An axis shows values from -{0} to {0}.",
                    LargestValue));
        }
    }

    private static void ThrowIfTooNarrowForItsOwnMagnitude(
        double lowest, double highest, long lowestIndex, long highestIndex)
    {
        if (Math.Abs(lowestIndex) > LargestTickIndex || Math.Abs(highestIndex) > LargestTickIndex)
        {
            throw new ArgumentOutOfRangeException(
                nameof(highest),
                highest,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The range {0} to {1} is too narrow beside its own magnitude: its ticks would be closer "
                    + "together than the values themselves can tell apart.",
                    lowest,
                    highest));
        }
    }
}
