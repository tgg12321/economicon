// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Text;

namespace Economicon.UI;

/// <summary>
/// Lays text out in one font at one pixel size, left to right, in left-aligned lines, into a glyph buffer the
/// caller owns. Every position it gives is a whole pixel, because every advance, bearing and kerning an
/// <see cref="IFontFace"/> reports is one.
/// </summary>
/// <remarks>
/// <para>
/// It wraps after a run of <c>U+0020 SPACE</c>, the one break opportunity it knows, and breaks a word wider
/// than the width between its glyphs. A space at a wrap point stays on the line it ended and adds nothing to
/// that line's width; the next line starts with the first glyph after the spaces.
/// </para>
/// <para>
/// It breaks lines at <c>\n</c>, <c>\r\n</c> and <c>\r</c>. Every other control character, a tab among them,
/// and every other kind of space are laid out as whatever glyph the face gives them, which for a face
/// without one is its missing glyph: this reads no line-breaking property and does no shaping, so it suits
/// scripts written one direction with no combining marks. Text that needs more belongs to a shaping engine,
/// which the design leaves to a later goal.
/// </para>
/// </remarks>
public static class TextLayout
{
    /// <summary>
    /// The largest pixel size text can be laid out at. A glyph at this size still fits one atlas page beside
    /// others, and text drawn larger is a job for distance fields rather than for coverage bitmaps.
    /// </summary>
    public const int LargestPixelSize = 512;

    /// <summary>No glyph went before, so the next one is not kerned, as <c>TextPen</c>'s own marker says.</summary>
    private const int NoGlyphBefore = -1;

    /// <summary>
    /// Lays <paramref name="text"/> out and returns what it came to. The glyphs with coverage to draw are
    /// written to the front of <paramref name="glyphs"/>, in reading order; a buffer as long as
    /// <paramref name="text"/> is always long enough.
    /// </summary>
    /// <param name="text">The text, in UTF-16. A lone surrogate is the face's missing glyph.</param>
    /// <param name="face">The font face, read for metrics, glyphs, advances and kerning.</param>
    /// <param name="pixelSize">The pixel size, from 1 to <see cref="LargestPixelSize"/>.</param>
    /// <param name="wrapWidth">The width in pixels to wrap at, 1 or more.</param>
    /// <param name="glyphs">The caller's buffer, whose first entries this fills.</param>
    /// <param name="lineHeight">
    /// How far apart to put the baselines, or null for the face's own
    /// <see cref="FontMetrics.Ascent"/> + <see cref="FontMetrics.Descent"/> + <see cref="FontMetrics.LineGap"/>.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is outside 1 to <see cref="LargestPixelSize"/>,
    /// <paramref name="wrapWidth"/> is below 1, or <paramref name="lineHeight"/> is negative.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="glyphs"/> is too small for the text.</exception>
    public static LaidOutText Of(
        ReadOnlySpan<char> text,
        IFontFace face,
        int pixelSize,
        int wrapWidth,
        Span<LaidOutGlyph> glyphs,
        int? lineHeight = null)
    {
        Check(face, pixelSize, wrapWidth, lineHeight);

        var metrics = face.Metrics(pixelSize);
        var pen = new TextPen(
            face,
            pixelSize,
            lineHeight ?? (metrics.Ascent + metrics.Descent + metrics.LineGap),
            wrapWidth,
            glyphs);

        var index = 0;
        while (index < text.Length)
        {
            var breakLength = LineBreakAt(text, index);
            if (breakLength > 0)
            {
                pen.Break();
                index += breakLength;
                continue;
            }

            // A lone surrogate, which decodes as invalid data, is the face's missing glyph rather than
            // U+FFFD's: a face may well have a replacement character of its own, and text that holds half a
            // surrogate pair is broken text, not a request to draw that character.
            var decoded = Rune.DecodeFromUtf16(text[index..], out var rune, out var characters);
            var glyph = decoded == OperationStatus.Done ? face.GlyphFor(rune.Value) : face.MissingGlyph;
            if (!pen.Place(glyph, isSpace: decoded == OperationStatus.Done && rune.Value == ' '))
            {
                throw new ArgumentException(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "The glyph buffer holds {0} glyphs and the text needs more: its first {1} characters "
                        + "of {2} already fill it. A buffer as long as the text is always enough, because "
                        + "every glyph takes at least one character.",
                        glyphs.Length,
                        index,
                        text.Length),
                    nameof(glyphs));
            }

            index += characters;
        }

        return pen.Finish();
    }

    /// <summary>
    /// Where the pen stands after <paramref name="text"/> on one line that never wraps, in pixels from that
    /// line's left edge. This is how a character index becomes an x: a glyph <see cref="Of"/> writes carries
    /// no character index and a space writes no glyph at all, so nothing in the glyph buffer can be read back
    /// as "the pixel before character n", and <see cref="LaidOutText.Width"/> drops a space at the end of a
    /// line while the pen stands past it.
    /// </summary>
    /// <param name="text">The text, in UTF-16, read as one line: a line break in it is a glyph like any other.</param>
    /// <param name="face">The font face, read for advances and kerning.</param>
    /// <param name="pixelSize">The pixel size, from 1 to <see cref="LargestPixelSize"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is outside 1 to <see cref="LargestPixelSize"/>.
    /// </exception>
    public static int PenAfter(ReadOnlySpan<char> text, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfLessThan(pixelSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelSize, LargestPixelSize);

        var pen = 0;
        var previousGlyph = NoGlyphBefore;
        var index = 0;
        while (index < text.Length)
        {
            var decoded = Rune.DecodeFromUtf16(text[index..], out var rune, out var characters);
            var glyph = decoded == OperationStatus.Done ? face.GlyphFor(rune.Value) : face.MissingGlyph;

            // Exactly what TextPen.Place does to the pen, for a space and for every other glyph alike:
            // kerning against the glyph before, then the glyph's own advance. TextPenTests holds the two
            // answers to each other over runs whose pairs kern both ways.
            pen += previousGlyph == NoGlyphBefore ? 0 : face.Kerning(previousGlyph, glyph, pixelSize);
            pen += face.MetricsOf(glyph, pixelSize).Advance;
            previousGlyph = glyph;
            index += characters;
        }

        return pen;
    }

    /// <summary>
    /// Where the pen stands after each of the first <c>i</c> UTF-16 units of <paramref name="text"/>, into
    /// <paramref name="pens"/>: <c>pens[0]</c> is 0 and <c>pens[text.Length]</c> is what
    /// <see cref="PenAfter"/> answers for the whole of it, in one walk rather than one walk per position.
    /// This is how a field turns a pointer's pixel back into a character index while a press drags a
    /// selection out, which asks after every boundary of the text in the same frame.
    /// </summary>
    /// <param name="text">The text, in UTF-16, read as one line that never wraps.</param>
    /// <param name="face">The font face, read for advances and kerning.</param>
    /// <param name="pixelSize">The pixel size, from 1 to <see cref="LargestPixelSize"/>.</param>
    /// <param name="pens">
    /// The caller's buffer, one entry longer than the text at least. A position inside a character of
    /// several units answers that whole character's end, because the pen stands nowhere in between.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is outside 1 to <see cref="LargestPixelSize"/>.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="pens"/> is too small for the text.</exception>
    public static void PenAfterEach(
        ReadOnlySpan<char> text, IFontFace face, int pixelSize, Span<int> pens)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfLessThan(pixelSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelSize, LargestPixelSize);
        if (pens.Length <= text.Length)
        {
            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "The buffer holds {0} positions and text of {1} characters has {2}.",
                    pens.Length,
                    text.Length,
                    text.Length + 1),
                nameof(pens));
        }

        var pen = 0;
        var previousGlyph = NoGlyphBefore;
        var index = 0;
        pens[0] = 0;
        while (index < text.Length)
        {
            var decoded = Rune.DecodeFromUtf16(text[index..], out var rune, out var characters);
            var glyph = decoded == OperationStatus.Done ? face.GlyphFor(rune.Value) : face.MissingGlyph;

            // The same two steps PenAfter takes, so the two answer alike over every prefix of the text.
            pen += previousGlyph == NoGlyphBefore ? 0 : face.Kerning(previousGlyph, glyph, pixelSize);
            pen += face.MetricsOf(glyph, pixelSize).Advance;
            previousGlyph = glyph;
            for (var unit = 1; unit <= characters; unit++)
            {
                pens[index + unit] = pen;
            }

            index += characters;
        }
    }

    /// <summary>
    /// How many of the glyphs <see cref="Of"/> writes come from <paramref name="text"/>, read as the start of
    /// one line. This is how a character index becomes a glyph index, which a kind drawing part of its text
    /// in an ink of its own needs: a space and any other character the face draws nothing for writes no
    /// glyph, so the two indices part company.
    /// </summary>
    /// <param name="text">The text, in UTF-16, read from the start of a line.</param>
    /// <param name="face">The font face, read for glyphs and their coverage.</param>
    /// <param name="pixelSize">The pixel size the text is laid out at.</param>
    internal static int GlyphsBefore(ReadOnlySpan<char> text, IFontFace face, int pixelSize)
    {
        var glyphs = 0;
        var index = 0;
        while (index < text.Length)
        {
            var breakLength = LineBreakAt(text, index);
            if (breakLength > 0)
            {
                index += breakLength;
                continue;
            }

            // Exactly what TextPen.Place writes a glyph for: never a space, and otherwise only a glyph the
            // face gives coverage to. The pen's wrapping moves glyphs about without adding or dropping any,
            // so the count holds whether the text wrapped or not.
            var decoded = Rune.DecodeFromUtf16(text[index..], out var rune, out var characters);
            var glyph = decoded == OperationStatus.Done ? face.GlyphFor(rune.Value) : face.MissingGlyph;
            var space = decoded == OperationStatus.Done && rune.Value == ' ';
            var metrics = face.MetricsOf(glyph, pixelSize);
            if (!space && metrics.Width > 0 && metrics.Height > 0)
            {
                glyphs++;
            }

            index += characters;
        }

        return glyphs;
    }

    private static void Check(IFontFace face, int pixelSize, int wrapWidth, int? lineHeight)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfLessThan(pixelSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelSize, LargestPixelSize);
        ArgumentOutOfRangeException.ThrowIfLessThan(wrapWidth, 1);
        if (lineHeight is { } given)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(given, nameof(lineHeight));
        }
    }

    // UAX #14 rule LB5 makes all three of these hard line breaks - "CR x LF", "CR !", "LF !" - and keeps
    // CR LF together as one. Everything else, a tab included, is left to the face.
    private static int LineBreakAt(ReadOnlySpan<char> text, int index) => text[index] switch
    {
        '\n' => 1,
        '\r' => index + 1 < text.Length && text[index + 1] == '\n' ? 2 : 1,
        _ => 0,
    };
}
