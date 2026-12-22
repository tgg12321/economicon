// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;

namespace SampleScene.Run;

/// <summary>
/// What one run of the sample drew, as the only thing it writes: the packs it found, the picture's size, how
/// many frames it drew, how many sprites reached the GPU and which tick's figures the last of them showed. An
/// agent reads it to see the run worked without a window being opened (design principle 7).
/// </summary>
/// <param name="ContentRoot">The folder the run looked for its packs in.</param>
/// <param name="Packs">The packs it loaded, in load order.</param>
/// <param name="Width">How wide the picture is, in pixels.</param>
/// <param name="Height">How tall the picture is, in pixels.</param>
/// <param name="Frames">How many frames the run drew.</param>
/// <param name="SpritesDrawn">How many sprites the last frame put on the GPU.</param>
/// <param name="SpritesSkipped">How many it skipped, a picture not having reached the GPU yet.</param>
/// <param name="FiguresDrawn">How many of those sprites were figures of the scene rather than glyphs.</param>
/// <param name="PublicationTick">The tick whose figures the last frame showed, or null if none had arrived.</param>
/// <param name="GlyphsDrawn">How many glyphs of the shown tick the last frame wrote over the scene.</param>
/// <param name="GlyphsPending">How many it could not write yet, their pictures not being rasterized.</param>
internal sealed record SampleSceneReport(
    string ContentRoot,
    IReadOnlyList<string> Packs,
    int Width,
    int Height,
    int Frames,
    int SpritesDrawn,
    int SpritesSkipped,
    int FiguresDrawn,
    long? PublicationTick,
    int GlyphsDrawn,
    int GlyphsPending)
{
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
            json.WriteNumber("width", this.Width);
            json.WriteNumber("height", this.Height);
            json.WriteNumber("frames", this.Frames);
            json.WriteNumber("spritesDrawn", this.SpritesDrawn);
            json.WriteNumber("spritesSkipped", this.SpritesSkipped);
            json.WriteNumber("figuresDrawn", this.FiguresDrawn);
            if (this.PublicationTick is { } tick)
            {
                json.WriteNumber("publicationTick", tick);
            }
            else
            {
                json.WriteNull("publicationTick");
            }

            json.WriteNumber("glyphsDrawn", this.GlyphsDrawn);
            json.WriteNumber("glyphsPending", this.GlyphsPending);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }
}
