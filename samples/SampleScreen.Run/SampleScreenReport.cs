// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.UI;

namespace SampleScreen.Run;

/// <summary>
/// What one run of the sample screen did, as the only thing it writes: the packs it found, the screen it
/// opened, the widgets it laid out, the publication tick those widgets showed and what its frames cost. An
/// agent reads it to see the run worked without a window being opened (design principle 7), and matches it
/// against the capture it asked for.
/// </summary>
/// <param name="ContentRoot">The folder the run looked for its packs in.</param>
/// <param name="Packs">The packs it loaded, in load order.</param>
/// <param name="Variant">
/// Which of the two sets of packs it loaded: the base pack alone, or that pack with the data mod over it.
/// Reported because the two draw different pictures of the same screen, and this is what says which.
/// </param>
/// <param name="Screen">The <c>pack:name</c> of the screen it opened.</param>
/// <param name="Widgets">The widgets the last frame laid out, the tree's own root among them.</param>
/// <param name="Capture">The picture the run wrote, or null for a run that opened a window instead.</param>
/// <param name="Width">How wide the picture or the window is, in pixels.</param>
/// <param name="Height">How tall it is, in pixels.</param>
/// <param name="Scale">
/// The pixels the screen was laid out and drawn at for every logical unit of it, as the exact ratio
/// <c>numerator/denominator</c>: the display's scale times the player's. Reported because the same screen at
/// the same number of logical units comes out at three different sizes, and this is what says which.
/// </param>
/// <param name="TakesTheWindowsInput">
/// Whether the window's own mouse, wheel, keys and typed text reach the screen, which is true of a windowed
/// run and false of one drawing a picture or driven by a client. Reported because a person at the window has
/// no other way to be seen using the screen: an agent reads this to know the connection is set.
/// </param>
/// <param name="Frames">How many frames the run drew.</param>
/// <param name="RequestedTick">The earliest tick the run was asked to show.</param>
/// <param name="PublicationTick">The tick the last frame's lines came from, or null if none had arrived.</param>
/// <param name="GpuBackend">The graphics API the frames were drawn with, or null without a renderer.</param>
/// <param name="Host">
/// The host's own frame report as it wrote it: pass order, submitted frames against completed-frame timing,
/// draw, instance and glyph counts and the pumped and response frames of injected input. Nested whole so the
/// run adds nothing to it and nothing of it is lost, which is where what a frame cost is read.
/// </param>
/// <param name="Ui">
/// The last frame of interface as the engine wrote it: the widgets and rows it laid out again, the rows it
/// drew, the glyph runs it rebuilt, its draw calls, its hit tests and the focused widget. Nested whole, the
/// host's report beside it, which is where a frame of a ten-thousand-row table is read to have worked on the
/// rows on show and no others.
/// </param>
/// <param name="Text">
/// What that frame's text drawing did: the glyphs it handed the renderer, the glyphs it asked for and could
/// not draw yet, the atlas pages still on their way to the GPU and what the atlas behind them holds. The
/// engine's own report of the text, which is what says a picture with no words in it is a picture of a run
/// whose glyphs never arrived rather than of a screen that has nothing to say.
/// </param>
internal sealed record SampleScreenReport(
    string ContentRoot,
    IReadOnlyList<string> Packs,
    string Variant,
    string Screen,
    int Widgets,
    string? Capture,
    int Width,
    int Height,
    string Scale,
    bool TakesTheWindowsInput,
    int Frames,
    long RequestedTick,
    long? PublicationTick,
    string? GpuBackend,
    string Host,
    string Ui,
    TextFrameReport Text)
{
    // The tree's own root and the one widget the smallest screen the packs can declare holds: a screen that
    // opened with nothing of its own is a screen the run did not draw.
    private const int SmallestScreen = 2;

    /// <summary>
    /// Whether the last frame put every word the screen says on it: it drew glyphs, it is waiting for none it
    /// asked for, and no page of the atlas is still on its way to the GPU. A frame that drew its boxes and
    /// none of its labels is a screen quietly missing its words, which this is what tells apart.
    /// </summary>
    public bool WordsDrawn =>
        this.Text.GlyphsDrawn > 0
        && this.Text.GlyphsPending == 0
        && this.Text.PagesWaitingForTheGpu == 0;

    /// <summary>
    /// Whether the run drew the screen it was asked for: a screen with widgets of its own, showing a
    /// publication at or past the tick the line asked to see, with its words on it. Only such a run writes a
    /// picture, so nothing that failed to lay the screen out or to carry its glyphs can be read as a screen
    /// that happened to be empty.
    /// </summary>
    public bool Complete =>
        this.Widgets >= SmallestScreen && this.PublicationTick >= this.RequestedTick && this.WordsDrawn;

    /// <summary>
    /// What an incomplete run got as far as drawing, in one line: a screen that opened without widgets, one
    /// that never saw a publication and one whose words never arrived read differently here, so whoever
    /// started the run is told which it was without reading the whole report.
    /// </summary>
    public string WhatItDrewInstead =>
        $"The sample laid out {this.Widgets} widgets of screen '{this.Screen}' showing tick "
        + $"{this.PublicationTick?.ToString(CultureInfo.InvariantCulture) ?? "none"}, and tick "
        + $"{this.RequestedTick} was asked for, in {this.Frames} frames. {this.WhatItsWordsDid} "
        + "No picture was written.";

    // What the last frame's text drawing got as far as, which is the one thing the numbers above cannot say:
    // a screen with every widget on it and none of its labels looks finished until this is read.
    private string WhatItsWordsDid =>
        this.WordsDrawn
            ? $"It drew {this.Text.GlyphsDrawn} glyphs."
            : $"It drew {this.Text.GlyphsDrawn} glyphs, is still waiting for {this.Text.GlyphsPending}, and "
                + $"{this.Text.PagesWaitingForTheGpu} of its atlas pages had not reached the GPU.";

    /// <summary>The report as one line of JSON, written by hand so no reflecting serializer is needed.</summary>
    public string ToJson()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteString("contentRoot", this.ContentRoot);
            json.WriteStartArray("packs");
            foreach (var pack in this.Packs)
            {
                json.WriteStringValue(pack);
            }

            json.WriteEndArray();
            json.WriteString("variant", this.Variant);
            json.WriteString("screen", this.Screen);
            json.WriteNumber("widgets", this.Widgets);
            json.WriteString("capture", this.Capture);
            json.WriteNumber("width", this.Width);
            json.WriteNumber("height", this.Height);
            json.WriteString("scale", this.Scale);
            json.WriteBoolean("takesTheWindowsInput", this.TakesTheWindowsInput);
            json.WriteNumber("frames", this.Frames);
            json.WriteNumber("requestedTick", this.RequestedTick);
            if (this.PublicationTick is { } tick)
            {
                json.WriteNumber("publicationTick", tick);
            }
            else
            {
                json.WriteNull("publicationTick");
            }

            json.WriteString("gpuBackend", this.GpuBackend);

            // The host's and the interface's reports are already JSON: written raw, so the run neither reads
            // them nor reshapes them. The text's is written here by the engine's own writer for the same
            // reason: the run adds nothing to it and nothing of it is lost.
            json.WritePropertyName("host");
            json.WriteRawValue(this.Host);
            json.WritePropertyName("ui");
            json.WriteRawValue(this.Ui);
            json.WritePropertyName("text");
            json.WriteRawValue(TheTextAs(this.Text));
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    // The engine's own writer owns the shape of a text report, and it writes to a stream of its own, so the
    // bytes it leaves are carried into this report whole rather than written again field by field here.
    private static string TheTextAs(TextFrameReport text)
    {
        using var written = new MemoryStream();
        TextFrameReportJson.Write(text, written);
        return Encoding.UTF8.GetString(written.ToArray());
    }
}
