// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// What the text scene lets an agent see of a pass: the last frame's reports as JSON, and the pictures of the
/// glyph atlas's pages (goal.md, <c>Visibility</c>). Both are read after a frame, never by one.
/// </summary>
public sealed partial class TextLoad
{
    // Where the pictures of the atlas's pages are to go, set by whoever asks for them and read by the work
    // thread: the pages may not be written on the thread that draws the frames (design section 4.2).
    private string? _pagesToWrite;

    /// <summary>
    /// The reports of the last frame as one JSON object - the renderer's under <c>frame</c> and the text
    /// stack's under <c>text</c> - or the JSON <c>null</c> before the first frame. The JSON is built here and
    /// nowhere else, so a measured frame never pays for it.
    /// </summary>
    public string LastFrameJson
    {
        get
        {
            if (_lastFrame is not { } frame)
            {
                return "null";
            }

            using var text = new MemoryStream();
            TextFrameReportJson.Write(_lastText, text);
            using var both = new MemoryStream();
            using (var writer = new Utf8JsonWriter(both))
            {
                writer.WriteStartObject();
                writer.WritePropertyName("frame");
                writer.WriteRawValue(frame.ToJson());
                writer.WritePropertyName("text");
                writer.WriteRawValue(text.ToArray());
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(both.ToArray());
        }
    }

    /// <summary>
    /// Writes a picture of every page of the scene's glyph atlas into <paramref name="folder"/>, which must
    /// already be there, and leaves their paths in what the scene reports (<see cref="LastFrameJson"/>), so
    /// whoever reads the report can open them and see what the run cached (goal.md, <c>Visibility</c>). The
    /// writing is queued on the thread glyphs are rasterized on and waited for here: the pages may not be
    /// written on the thread that draws the frames, and nothing may rasterize while they are (section 4.2).
    /// Never called by a measured frame.
    /// </summary>
    /// <exception cref="ArgumentNullException">No folder.</exception>
    /// <exception cref="InvalidOperationException">
    /// A pass of the thread the pages are written on failed.
    /// </exception>
    public void WriteAtlasPages(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        Volatile.Write(ref _pagesToWrite, folder);
        _work.Wake();
        _work.WaitForThePassAskedFor();
        if (_work.Failure is { } failure)
        {
            throw new InvalidOperationException(
                "The text scene could not write the pictures of its atlas's pages.", failure);
        }

        // The report the scene hands out is the last frame's, taken on the frame thread; the paths the
        // writing left behind reach it only when it is read again.
        _lastText = _scene.Drawer.Report;
    }
}
