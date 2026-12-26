// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.UI;

/// <summary>
/// Writes one frame of interface as JSON, so an agent can read what the frame cost without a window. One
/// object, with these fields in this order:
/// <list type="bullet">
/// <item><description>
/// <c>widgetsLaidOut</c>, <c>glyphRunsRebuilt</c>: what the frame's layout reached and what text it built
/// again.
/// </description></item>
/// <item><description>
/// <c>rowsLaidOut</c>, <c>rowsDrawn</c>: how many rows of the widgets whose content is rows that layout
/// worked on and how many the frame drew, which is the rows on show and never a whole source.
/// </description></item>
/// <item><description><c>uiDrawCalls</c>: how many draw calls the interface pass issued.</description></item>
/// <item><description><c>hitTests</c>: how many points the frame tested the screen at.</description></item>
/// <item><description>
/// <c>focusedWidget</c>: the widget the keyboard belonged to, or -1 when none did.
/// </description></item>
/// </list>
/// </summary>
public static class UiFrameReportJson
{
    /// <summary>Writes <paramref name="report"/> as one JSON object.</summary>
    /// <param name="report">What the frame cost, from <see cref="UiFrameReport.Of"/>.</param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
    public static void Write(UiFrameReport report, Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteNumber("widgetsLaidOut", report.WidgetsLaidOut);
        writer.WriteNumber("glyphRunsRebuilt", report.GlyphRunsRebuilt);
        writer.WriteNumber("rowsLaidOut", report.RowsLaidOut);
        writer.WriteNumber("rowsDrawn", report.RowsDrawn);
        writer.WriteNumber("uiDrawCalls", report.UiDrawCalls);
        writer.WriteNumber("hitTests", report.HitTests);
        writer.WriteNumber("focusedWidget", report.FocusedWidget);
        writer.WriteEndObject();
    }
}
