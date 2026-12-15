// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.UI;

/// <summary>
/// Writes a glyph atlas's statistics as JSON, so whatever asked can read how full the atlas is and how hard
/// it is working. One object, with one field per <see cref="AtlasStatistics"/> value in that order.
/// </summary>
public static class AtlasStatisticsJson
{
    /// <summary>Writes <paramref name="statistics"/> as one JSON object.</summary>
    /// <param name="statistics">What the atlas reported, from <see cref="GlyphAtlas.Statistics"/>.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
    public static void Write(AtlasStatistics statistics, Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        Write(statistics, writer);
    }

    /// <summary>
    /// Writes <paramref name="statistics"/> as one JSON object through a writer the caller owns, so a larger
    /// report can hold the same fields (<see cref="TextFrameReportJson"/>).
    /// </summary>
    internal static void Write(AtlasStatistics statistics, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteNumber("pages", statistics.Pages);
        writer.WriteNumber("fractionUsed", statistics.FractionUsed);
        writer.WriteNumber("glyphsCached", statistics.GlyphsCached);
        writer.WriteNumber("rasterizedThisFrame", statistics.RasterizedThisFrame);
        writer.WriteNumber("pending", statistics.Pending);
        writer.WriteNumber("evicted", statistics.Evicted);
        writer.WriteNumber("refills", statistics.Refills);
        writer.WriteEndObject();
    }
}
