// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.UI;

/// <summary>
/// An axis's labels: the digits of each tick, and which ticks keep one when they will not all fit.
/// </summary>
/// <remarks>
/// <para>
/// Labels are formatted culture-invariantly, with as many decimal places as the step has, so a chart reads
/// the same under every system language. A player's language changes the words around a chart, which a
/// translation gives; it never changes which digits a number is written with, because a chart is read beside
/// the tables and the tooltips that print the same numbers.
/// </para>
/// <para>
/// When the labels will not all fit, every <c>n</c>th tick keeps one, counting from the lowest, rather than
/// each label being kept if it happens to clear the last one kept. A whole step leaves the gaps even, which
/// is what Chart.js's own auto-skip does ("Keeps the indexes from <c>start</c> to <c>end</c>, both included,
/// <c>step</c> apart", core.scale.autoskip.js), and an uneven run of gaps is what a reader notices first.
/// </para>
/// </remarks>
public readonly partial record struct ChartAxis
{
    /// <summary>
    /// The most characters one label can take, which is the room a caller leaves for each of them. A value
    /// an axis shows has at most 22 digits before the point and a sign, or a step's worth of decimals after
    /// it, and never both.
    /// </summary>
    public const int LongestLabel = 32;

    // A label is one line of a few characters, so the width text is laid out to wrap at is one no label can
    // reach rather than a number of its own.
    private const int NeverWraps = int.MaxValue / 2;

    /// <summary>
    /// Writes the axis's ticks and their labels, dropping the labels that would overlap at this pixel size
    /// and plot size, and answers what it came to. The ticks that kept a label are the first
    /// <see cref="AxisLabels.Kept"/> entries of <paramref name="into"/>, in order from the lowest value.
    /// </summary>
    /// <param name="into">
    /// The caller's buffer for the ticks, <see cref="TickCount"/> entries or longer.
    /// </param>
    /// <param name="labels">
    /// The caller's buffer for the label text, <see cref="TickCount"/> times <see cref="LongestLabel"/>
    /// characters or longer. Each tick says where in it its own label starts.
    /// </param>
    /// <param name="face">The font face the labels will be drawn with, read for their widths.</param>
    /// <param name="pixelSize">The pixel size they will be drawn at.</param>
    /// <param name="labelGap">
    /// The fewest pixels to leave between two labels, which is the chart's own spacing in pixels.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is outside 1 to <see cref="TextLayout.LargestPixelSize"/>, or
    /// <paramref name="labelGap"/> is negative.
    /// </exception>
    /// <exception cref="ArgumentException">Either buffer is too small for the axis's ticks.</exception>
    public AxisLabels LayOutLabels(
        Span<AxisTick> into, Span<char> labels, IFontFace face, int pixelSize, int labelGap)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfLessThan(pixelSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelSize, TextLayout.LargestPixelSize);
        ArgumentOutOfRangeException.ThrowIfNegative(labelGap);
        ThrowIfTooSmallForTheTicks(into, labels);

        Span<char> label = stackalloc char[LongestLabel];
        Span<LaidOutGlyph> glyphs = stackalloc LaidOutGlyph[LongestLabel];
        var decimals = DecimalsOfTheStep();

        var widest = 0;
        for (var tick = 0; tick < TickCount; tick++)
        {
            var written = WriteLabel(ValueOfTick(tick), decimals, label);
            widest = Math.Max(widest, TextLayout.Of(label[..written], face, pixelSize, NeverWraps, glyphs).Width);
        }

        var metrics = face.Metrics(pixelSize);
        var alongTheAxis = Direction == AxisDirection.Across
            ? widest
            : metrics.Ascent + metrics.Descent + metrics.LineGap;
        var step = StepBetweenLabels(alongTheAxis + labelGap);

        var kept = 0;
        for (var tick = 0; tick < TickCount; tick += step)
        {
            var value = ValueOfTick(tick);
            var start = kept * LongestLabel;
            var written = WriteLabel(value, decimals, labels[start..(start + LongestLabel)]);
            into[kept] = new AxisTick(value, PixelOf(value), start, written);
            kept++;
        }

        return new AxisLabels(kept, TickCount - kept, widest);
    }

    /// <summary>
    /// How many ticks on from one labelled tick the next labelled one is, so that no two labels come within
    /// <paramref name="roomALabelNeeds"/> pixels of each other.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Ticks are evenly spaced in value, so they are evenly spaced in pixels to within the pixel each one is
    /// rounded to: asking a whole step for one pixel more than a label needs covers that rounding.
    /// </para>
    /// <para>
    /// Where a wider step divides the ticks evenly it is taken instead, so the highest tick keeps its label
    /// as well as the lowest. The ends of an axis are the range the chart is showing, and a plot whose top
    /// value is the one unlabelled number on the axis is the one a reader most wants to read. It costs a
    /// label or two: a step of 10 over 11 ticks shows 2 of them where a step of 6 would have shown 2 as well,
    /// but the second of those would not have been the highest.
    /// </para>
    /// </remarks>
    private int StepBetweenLabels(int roomALabelNeeds)
    {
        var spacing = (double)(PlotPixels - 1) / (TickCount - 1);
        var smallest = Math.Max(1, (int)Math.Ceiling((roomALabelNeeds + 1) / spacing));
        for (var step = smallest; step <= TickCount - 1; step++)
        {
            if ((TickCount - 1) % step == 0)
            {
                return step;
            }
        }

        return smallest;
    }

    // The step is a mantissa times a power of ten, so a tick needs exactly as many decimal places as the
    // power of ten is below zero: no tick of a step of 0.05 has a third decimal place, and none of a step of
    // 10 has one at all.
    private int DecimalsOfTheStep() => Math.Max(0, -_exponent);

    private static int WriteLabel(double value, int decimals, Span<char> into)
    {
        Span<char> format = stackalloc char[3];
        format[0] = 'F';
        var length = 1;
        if (decimals >= 10)
        {
            format[length++] = (char)('0' + (decimals / 10));
        }

        format[length++] = (char)('0' + (decimals % 10));

        if (!value.TryFormat(into, out var written, format[..length], CultureInfo.InvariantCulture))
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "A label of {0} to {1} decimal places is longer than the {2} characters a label is given.",
                    value,
                    decimals,
                    into.Length),
                nameof(into));
        }

        return written;
    }

    private void ThrowIfTooSmallForTheTicks(Span<AxisTick> into, Span<char> labels)
    {
        if (into.Length < TickCount)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The axis has {0} ticks and the buffer holds {1}.",
                    TickCount,
                    into.Length),
                nameof(into));
        }

        if (labels.Length < TickCount * LongestLabel)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The axis's {0} labels need {1} characters and the buffer holds {2}.",
                    TickCount,
                    TickCount * LongestLabel,
                    labels.Length),
                nameof(labels));
        }
    }
}
