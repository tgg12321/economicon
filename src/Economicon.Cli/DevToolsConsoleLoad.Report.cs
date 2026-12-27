// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Render;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>What a pass of the scene leaves behind for a report, a test and the row's own verdict to read.</summary>
internal sealed partial class DevToolsConsoleLoad
{
    /// <summary>Whether the tools are open over the table right now.</summary>
    internal bool ToolsAreOpen => _screen.IsOpen;

    /// <summary>The console lines the pass's frames have run.</summary>
    internal long ConsoleLinesRun => _linesRun;

    /// <summary>Console lines the tools would not run, which a pass of this scene must have none of.</summary>
    internal long LinesRefused => _linesRefused;

    /// <summary>Why the last refused line was refused, so a miss says what the click never reached.</summary>
    internal InputRefusal LastRefusal => _lastRefusal;

    /// <summary>The frames the pass has run.</summary>
    internal long FramesRun => _framesRun;

    /// <summary>The rows the table's source holds, which is what the scene is a table of.</summary>
    internal int TableRows => _size.Rows;

    /// <summary>The characters of the tools the last frame drew, or none on a frame with them shut.</summary>
    internal int ToolsGlyphsDrawn => _toolsGlyphs;

    /// <summary>
    /// The characters that reached the glyph atlas after the setup frames, which is none: the setup draws every
    /// character the scene can show, so no frame of a pass rasterizes one.
    /// </summary>
    internal long GlyphsAddedSinceTheSetup => GlyphsCached - _glyphsAtTheStart;

    private long GlyphsCached => _text?.Report.Atlas.GlyphsCached ?? 0;

    /// <summary>The draw calls the last frame's interface pass issued.</summary>
    internal int UiDrawCalls => _render is { } frame ? frame.Passes[(int)RenderPass.Ui].DrawCalls : 0;

    /// <summary>
    /// The bytes the threads a frame hands work to have allocated: the host's own art and upload threads and
    /// the thread glyphs are rasterized and carried to the GPU on. A measurement counts them beside the frame
    /// thread's own, because work pushed off the frame is still work the scene does.
    /// </summary>
    internal long BytesTheOtherThreadsAllocated => _host.BytesTheLoadingThreadsAllocated + _work.BytesAllocated;

    /// <inheritdoc cref="UiScene.MeasuredUnder"/>
    internal string MeasuredUnder =>
        DrawnUnder.Line(_host.GpuBackend, _size.AreaWidth, _size.AreaHeight, _host.FramesInFlight);

    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    internal string Produced =>
        $"{_table.Produced}, the tools {(_screen.IsOpen ? "open" : "closed")} over it, "
        + FormattableString.Invariant(
            $"{_linesRun} console lines run, {_toolsQuads} boxes and {_toolsGlyphs} characters of them drawn in {UiDrawCalls} interface draw calls");

    /// <summary>
    /// What the last frame laid out, ran and drew, as one JSON object, or the JSON <c>null</c> before the
    /// first frame (.claude/rules/visibility.md). Built here and nowhere else, so no measured frame pays for it.
    /// </summary>
    internal string LastFrameJson
    {
        get
        {
            if (_framesRun == 0)
            {
                return "null";
            }

            using var json = new MemoryStream();
            using (var writer = new Utf8JsonWriter(json))
            {
                writer.WriteStartObject();
                writer.WriteNumber("frame", _table.LastFrame);
                writer.WriteBoolean("toolsAreOpen", _screen.IsOpen);
                writer.WriteNumber("consoleLinesRun", _linesRun);
                writer.WriteNumber("linesRefused", _linesRefused);
                writer.WriteString("lastRefusal", _lastRefusal.ToString());
                writer.WriteNumber("framesRun", _framesRun);
                writer.WriteNumber("tableRows", _size.Rows);
                writer.WriteNumber("rowsLaidOut", _table.RowsLaidOut);
                writer.WriteNumber("widgetsLaidOut", _table.WidgetsLaidOutAgain);
                writer.WriteNumber("sortsRun", _table.SortsRun);
                writer.WriteNumber("toolsQuads", _toolsQuads);
                writer.WriteNumber("toolsGlyphs", _toolsGlyphs);
                writer.WriteNumber("uiDrawCalls", UiDrawCalls);
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }

    /// <summary>
    /// The whole numbers a pass leaves behind: the table's own, and beside them whether the tools were open,
    /// the console lines run, the lines refused and what a frame drew of the tools
    /// (.claude/rules/visibility.md). Read after a pass, never by a frame.
    /// </summary>
    internal IReadOnlyDictionary<string, long> Counts() =>
        new Dictionary<string, long>(_table.Counts(), StringComparer.Ordinal)
        {
            ["toolsAreOpen"] = _screen.IsOpen ? 1 : 0,
            ["consoleLinesRun"] = _linesRun,
            ["linesRefused"] = _linesRefused,
            ["tableRows"] = _size.Rows,
            ["toolsQuads"] = _toolsQuads,
            ["toolsGlyphs"] = _toolsGlyphs,
            ["uiDrawCalls"] = UiDrawCalls,
            ["glyphsAddedSinceTheSetup"] = GlyphsAddedSinceTheSetup,
        };

    /// <summary>
    /// What the scene itself failed at, or nothing: the row's own promises, so a miss fails the row rather
    /// than leaving a number for somebody to read off the report.
    /// </summary>
    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (_work.Failure is { } failure)
        {
            faults.Add($"the scene could not carry its glyphs to the GPU: {failure.Message}");
        }

        if (GlyphsAddedSinceTheSetup is > 0 and var added)
        {
            faults.Add(FormattableString.Invariant(
                $"{added} characters were first drawn after the setup, which draws every character the scene shows"));
        }

        if (_linesRefused > 0)
        {
            faults.Add(FormattableString.Invariant(
                $"the tools would not run {_linesRefused} console lines: the last was refused as {_lastRefusal}"));
        }

        if (_screen.IsOpen && _linesRun != _framesRun * LinesAFrame)
        {
            faults.Add(FormattableString.Invariant(
                $"the open row ran {_linesRun} console lines over {_framesRun} frames, where it runs {LinesAFrame} a frame"));
        }

        if (!_screen.IsOpen && (_linesRun > 0 || _toolsGlyphs > 0))
        {
            faults.Add(FormattableString.Invariant(
                $"the closed row ran {_linesRun} console lines and drew {_toolsGlyphs} characters of the tools, where its tools are shut"));
        }

        return faults;
    }
}
