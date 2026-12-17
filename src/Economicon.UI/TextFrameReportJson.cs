// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.UI;

/// <summary>
/// Writes one frame's text drawing as JSON, so an agent can see why the text on screen is not what it
/// expected without a window. One object, with these fields in this order:
/// <list type="bullet">
/// <item><description>
/// <c>glyphsDrawn</c>, <c>glyphsPending</c>: how many glyphs the frame handed the renderer, and how many it
/// could not draw yet.
/// </description></item>
/// <item><description><c>pagesWaitingForTheGpu</c>: how many pages have pixels on their way.</description></item>
/// <item><description>
/// <c>atlas</c>: the atlas's statistics, the object <see cref="AtlasStatisticsJson"/> writes.
/// </description></item>
/// <item><description>
/// <c>atlasPages</c>: the paths of the page pictures, in page order, empty until a caller asks for them.
/// </description></item>
/// </list>
/// </summary>
public static class TextFrameReportJson
{
    /// <summary>Writes <paramref name="report"/> as one JSON object.</summary>
    /// <param name="report">What the frame's text drawing did, from <see cref="TextDrawer.Report"/>.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
    public static void Write(TextFrameReport report, Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteNumber("glyphsDrawn", report.GlyphsDrawn);
        writer.WriteNumber("glyphsPending", report.GlyphsPending);
        writer.WriteNumber("pagesWaitingForTheGpu", report.PagesWaitingForTheGpu);
        writer.WritePropertyName("atlas");
        AtlasStatisticsJson.Write(report.Atlas, writer);
        writer.WriteStartArray("atlasPages");
        foreach (var path in report.AtlasPages.Span)
        {
            writer.WriteStringValue(path);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
