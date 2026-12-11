// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;

namespace Economicon.UI;

/// <summary>
/// Writes a laid-out run of text as JSON, so whatever asked for the layout can see what it came to without
/// drawing it. One object, with these fields in this order:
/// <list type="bullet">
/// <item><description><c>pixelSize</c>: the pixel size it was laid out at.</description></item>
/// <item><description>
/// <c>width</c>, <c>height</c>: the run's size in pixels, from <see cref="LaidOutText"/>.
/// </description></item>
/// <item><description><c>lines</c>: the lines it took.</description></item>
/// <item><description>
/// <c>glyphs</c>, <c>missingGlyphs</c>: how many glyphs it placed, and how many of its code points came to
/// the face's missing glyph.
/// </description></item>
/// <item><description>
/// <c>positions</c>: one object per glyph, in reading order, each <c>glyph</c>, <c>x</c> and <c>y</c> from
/// <see cref="LaidOutGlyph"/>: <c>y</c> is on the glyph's baseline.
/// </description></item>
/// </list>
/// </summary>
public static class LaidOutTextJson
{
    /// <summary>Writes <paramref name="laidOut"/> and its glyphs as one JSON object.</summary>
    /// <param name="laidOut">What the run came to, from <see cref="TextLayout.Of"/>.</param>
    /// <param name="glyphs">
    /// The run's glyphs: the first <see cref="LaidOutText.GlyphCount"/> entries of the buffer layout filled.
    /// </param>
    /// <param name="output">
    /// The stream to write to, which the caller owns: this neither closes it nor rewinds it, and leaves it
    /// positioned after the last byte written.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="glyphs"/> holds fewer glyphs than <paramref name="laidOut"/> counted.
    /// </exception>
    public static void Write(LaidOutText laidOut, ReadOnlySpan<LaidOutGlyph> glyphs, Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);

        // Checked before a byte is written, so a run whose glyphs are not all here never leaves half an
        // object in the caller's stream.
        if (glyphs.Length < laidOut.GlyphCount)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The run laid out {0} glyphs and only {1} of them were handed over.",
                    laidOut.GlyphCount,
                    glyphs.Length),
                nameof(glyphs));
        }

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteNumber("pixelSize", laidOut.PixelSize);
        writer.WriteNumber("width", laidOut.Width);
        writer.WriteNumber("height", laidOut.Height);
        writer.WriteNumber("lines", laidOut.Lines);
        writer.WriteNumber("glyphs", laidOut.GlyphCount);
        writer.WriteNumber("missingGlyphs", laidOut.MissingGlyphCount);
        writer.WriteStartArray("positions");
        foreach (var glyph in glyphs[..laidOut.GlyphCount])
        {
            writer.WriteStartObject();
            writer.WriteNumber("glyph", glyph.Glyph);
            writer.WriteNumber("x", glyph.X);
            writer.WriteNumber("y", glyph.Y);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
