// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.UI;

/// <summary>
/// Writes an axis and the labels it laid out as JSON, so an agent can read a chart's axis without a window.
/// One object, with these fields in this order:
/// <list type="bullet">
/// <item><description><c>lowest</c>, <c>highest</c>: the values on the plot's two edges.</description></item>
/// <item><description><c>step</c>: the value between one tick and the next.</description></item>
/// <item><description><c>plotPixels</c>: how many pixels of plot the axis spans.</description></item>
/// <item><description><c>direction</c>: <c>across</c> or <c>up</c>.</description></item>
/// <item><description><c>tickCount</c>: how many ticks the axis has.</description></item>
/// <item><description><c>labelsKept</c>, <c>labelsDropped</c>: how many of them were labelled and how many
/// had to go unlabelled to keep the labels from overlapping.</description></item>
/// <item><description><c>widestLabel</c>: the widest label in pixels.</description></item>
/// <item><description><c>ticks</c>: the labelled ticks, each with its <c>value</c>, the <c>pixel</c> it falls
/// on and its <c>label</c>.</description></item>
/// </list>
/// </summary>
public static class ChartAxisJson
{
    /// <summary>Writes an axis and its labels as one JSON object.</summary>
    /// <param name="axis">The axis.</param>
    /// <param name="labels">What <see cref="ChartAxis.LayOutLabels"/> answered.</param>
    /// <param name="ticks">The ticks it wrote, of which the first <see cref="AxisLabels.Kept"/> are read.</param>
    /// <param name="labelText">The characters it wrote the labels into.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="ticks"/> holds fewer ticks than were kept.</exception>
    public static void Write(
        ChartAxis axis,
        AxisLabels labels,
        ReadOnlySpan<AxisTick> ticks,
        ReadOnlySpan<char> labelText,
        Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (ticks.Length < labels.Kept)
        {
            throw new ArgumentException(
                $"The labels say {labels.Kept} ticks were kept and only {ticks.Length} were passed.",
                nameof(ticks));
        }

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteNumber("lowest", axis.Lowest);
        writer.WriteNumber("highest", axis.Highest);
        writer.WriteNumber("step", axis.Step);
        writer.WriteNumber("plotPixels", axis.PlotPixels);
        writer.WriteString("direction", axis.Direction == AxisDirection.Up ? "up" : "across");
        writer.WriteNumber("tickCount", axis.TickCount);
        writer.WriteNumber("labelsKept", labels.Kept);
        writer.WriteNumber("labelsDropped", labels.Dropped);
        writer.WriteNumber("widestLabel", labels.WidestLabel);
        writer.WriteStartArray("ticks");
        for (var tick = 0; tick < labels.Kept; tick++)
        {
            writer.WriteStartObject();
            writer.WriteNumber("value", ticks[tick].Value);
            writer.WriteNumber("pixel", ticks[tick].Pixel);
            writer.WriteString(
                "label", labelText.Slice(ticks[tick].LabelStart, ticks[tick].LabelLength));
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
