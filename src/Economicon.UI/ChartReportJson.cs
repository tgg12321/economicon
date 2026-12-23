// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.UI;

/// <summary>
/// Writes what a chart cost the last frame as JSON, so an agent can see a chart without a window. One object,
/// with these fields in this order:
/// <list type="bullet">
/// <item><description><c>pointsHeld</c>: how many points the chart's rings hold.</description></item>
/// <item><description><c>pointsRead</c>: how many of them the last frame read.</description></item>
/// <item><description><c>pointsDrawn</c>: how many the reductions handed the chart.</description></item>
/// <item><description><c>segments</c>: how many line segments it wrote.</description></item>
/// </list>
/// </summary>
public static class ChartReportJson
{
    /// <summary>Writes <paramref name="report"/> as one JSON object.</summary>
    /// <param name="report">What the chart counted, from <see cref="LineChartWidget.Report"/>.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
    public static void Write(ChartReport report, Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteNumber("pointsHeld", report.PointsHeld);
        writer.WriteNumber("pointsRead", report.PointsRead);
        writer.WriteNumber("pointsDrawn", report.PointsDrawn);
        writer.WriteNumber("segments", report.Segments);
        writer.WriteEndObject();
    }
}
