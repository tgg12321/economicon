// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using Economicon.Core;
using Economicon.Render;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The screen of readouts the drawn benchmarks measure: 20,000 glyphs laid out as 25 section headings and
/// 500 rows of a label and a count, with every digit of every count a different digit each frame. It owns the
/// text and the layout and draws through <see cref="TextDrawer"/> alone, so the same screen is the whole of
/// <see cref="TextLoad"/>'s scene and one part of the combined <c>frame-load</c> frame
/// (work/m4-frame-bench/goal.md, <c>frame-load</c>).
/// </summary>
/// <remarks>
/// Every buffer is made when the screen is, so a frame writes the counts, lays the text out and draws it and
/// allocates nothing. Reading a font and rasterizing glyphs are the caller's to keep off the frame thread
/// (design section 4.2); what a frame finds missing it draws without.
/// </remarks>
internal sealed class TextScreen
{
    /// <summary>The glyphs on screen every frame (goal.md, <c>Performance</c>).</summary>
    internal const int Glyphs = 20_000;

    /// <summary>The glyphs that are a different glyph every frame: the digits of the counts.</summary>
    internal const int ChangingGlyphs = 2_000;

    /// <summary>The body text's size in pixels: at 16, 20,000 glyphs is a 2560 by 1440 screen nearly full.</summary>
    internal const int BodySize = 16;

    /// <summary>The headings' size in pixels.</summary>
    internal const int HeadingSize = 24;

    /// <summary>The number the body font is registered under, and the heading font's.</summary>
    internal const int BodyFont = 0;

    /// <inheritdoc cref="BodyFont"/>
    internal const int HeadingFont = 1;

    /// <summary>
    /// A page of this size holds every glyph the screen uses - the alphabet in both cases and ten digits, at
    /// each of its two sizes - so every frame after the first draws from cached glyphs.
    /// </summary>
    internal const int CachedPageSize = 512;

    /// <summary>The padding between two glyphs on an atlas page, in texels.</summary>
    internal const int Padding = 1;

    /// <summary>The engine's own per-frame rasterizing budget (work/m4-text/progress.md, T5).</summary>
    internal const int PixelBudgetPerFrame = 65_536;

    /// <summary>
    /// The largest font file the library will read. A real font file is tens of kilobytes; the limit is there
    /// so a file that is not one is refused.
    /// </summary>
    internal const int LargestFontBytes = 4 * 1024 * 1024;

    // Rows of a label and a count in the body font, and section headings in the heading font:
    // Rows * (LabelGlyphs + DigitGlyphs) + Headings * HeadingGlyphs is Glyphs, and Rows * DigitGlyphs is
    // ChangingGlyphs.
    private const int Rows = 500;
    private const int Headings = 25;
    private const int Runs = Headings + Rows;
    private const int DigitGlyphs = 4;
    private const int LabelGlyphs = 34;
    private const int HeadingGlyphs = 40;

    // The width a run wraps at, and the letters a word is grouped into: a row fits on one line of the body
    // font and a heading takes two, so a frame walks both the plain path and the one that moves a word down.
    private const int WrapWidth = 420;
    private const int LettersAWord = 8;

    // The characters of one run: its letters, a space after every whole word but the last, and for a row a
    // space and the digits of its count.
    private const int LabelChars = LabelGlyphs + ((LabelGlyphs - 1) / LettersAWord) + 1;
    private const int RowChars = LabelChars + DigitGlyphs;
    private const int HeadingChars = HeadingGlyphs + ((HeadingGlyphs - 1) / LettersAWord);

    // Both cases, so the atlas holds the letters a label is written in whichever case they fall in.
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

    // Opaque white: the glyphs carry their own coverage, so premultiplied alpha leaves the tint as it is.
    private static readonly Rgba TextColour = new(255, 255, 255, 255);

    // One flat buffer for the rows and one for the headings, each run a fixed-length span in it; only a row's
    // last DigitGlyphs characters are written again, by the frame that changes its count. One run's glyphs
    // are laid out into a buffer every run reuses: the longest run is a heading, and a buffer as long as the
    // text is always enough (TextLayout.Of).
    private readonly char[] _rowText = TextOf(Rows, RowChars, LabelGlyphs);
    private readonly char[] _headingText = TextOf(Headings, HeadingChars, HeadingGlyphs);
    private readonly LaidOutGlyph[] _glyphs = new LaidOutGlyph[Math.Max(RowChars, HeadingChars)];

    // Where the runs go: as many columns of runs as the target is wrapping widths wide, so every glyph of the
    // screen is on it rather than piled past its bottom edge.
    private readonly int _runsAColumn;
    private readonly int _rowStep;

    /// <summary>A screen laid out for a <paramref name="width"/> by <paramref name="height"/> target.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A target with no pixels on a side.</exception>
    internal TextScreen(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        var columns = Math.Max(1, width / WrapWidth);
        _runsAColumn = (Runs + columns - 1) / columns;
        _rowStep = Math.Max(1, height / _runsAColumn);
    }

    /// <summary>The font the screen is written in, which both of its sizes are rasterized from.</summary>
    internal static NamespacedId BodyFontId => new("benchpack:body");

    /// <inheritdoc cref="BodyFontId"/>
    internal static NamespacedId HeadingFontId => new("benchpack:heading");

    /// <summary>
    /// The count row <paramref name="row"/> shows in frame <paramref name="frame"/>: four digits, every one
    /// of them a different digit from the frame before, so each of the 500 rows changes all four of its
    /// glyphs every frame.
    /// </summary>
    internal static int CountFor(int frame, int row)
    {
        // The leading digit walks 1 to 9, so the count is four digits wide in every frame.
        var thousands = 1 + (((frame + row) % 9) + 9) % 9;
        return (1000 * thousands)
            + (100 * Digit(frame + (3 * row) + 1))
            + (10 * Digit(frame + (5 * row) + 2))
            + Digit(frame + (7 * row) + 3);
    }

    /// <summary>
    /// The font the screen draws in: a real TrueType file, because a stand-in whose glyphs are boxes
    /// rasterizes in a fraction of the time and would understate the budget
    /// (work/m4-text/progress.md, T10).
    /// </summary>
    internal static byte[] ReadTheFontFile() =>
        File.ReadAllBytes(
            Path.Combine(AppContext.BaseDirectory, "fonts", "syncopate", "Syncopate-Regular.ttf"));

    /// <summary>
    /// A supply over a page that holds every glyph the screen draws, rasterizing at the engine's own budget
    /// a pass.
    /// </summary>
    internal static GlyphSupply SupplyOver(FontLibrary fonts, JsonLinesLogger logger) =>
        new(new GlyphAtlas(CachedPageSize, pageCount: 1, Padding), fonts, PixelBudgetPerFrame, logger);

    /// <summary>
    /// Writes every row's count again, lays the whole screen out and draws it into the pass the interface
    /// belongs in. A font the library has not read yet is skipped, so a screen whose second font is still
    /// coming draws its rows and not its headings. Nothing here allocates.
    /// </summary>
    internal void Draw(TextDrawer drawer, FontLibrary fonts, int frame)
    {
        for (var heading = 0; heading < Headings; heading++)
        {
            this.Draw(
                drawer, fonts, _headingText.AsSpan(heading * HeadingChars, HeadingChars), HeadingFont,
                HeadingSize, heading);
        }

        for (var row = 0; row < Rows; row++)
        {
            var text = _rowText.AsSpan(row * RowChars, RowChars);
            if (!CountFor(frame, row).TryFormat(
                    text[LabelChars..], out var digits, provider: CultureInfo.InvariantCulture)
                || digits != DigitGlyphs)
            {
                throw new InvalidOperationException(
                    FormattableString.Invariant(
                        $"Row {row}'s count in frame {frame} is not {DigitGlyphs} digits wide."));
            }

            this.Draw(drawer, fonts, text, BodyFont, BodySize, Headings + row);
        }
    }

    private static int Digit(int of) => ((of % 10) + 10) % 10;

    // One run of text per row or heading, in one buffer: letters in words, then a space and room for the
    // digits where a row has a count. The letters differ from run to run, so the atlas ends up holding the
    // whole alphabet in both cases rather than one word's worth.
    private static char[] TextOf(int runs, int chars, int letters)
    {
        var text = new char[runs * chars];
        Array.Fill(text, ' ');
        for (var run = 0; run < runs; run++)
        {
            var at = run * chars;
            for (var letter = 0; letter < letters; letter++)
            {
                if (letter > 0 && letter % LettersAWord == 0)
                {
                    at++;
                }

                text[at++] = Alphabet[((run * 31) + (letter * 7)) % Alphabet.Length];
            }
        }

        return text;
    }

    // One run of the screen. A font the library has not been told about yet would be refused by name, so a
    // screen's headings draw nothing until its second font is registered.
    private void Draw(
        TextDrawer drawer, FontLibrary fonts, ReadOnlySpan<char> text, int font, int pixelSize, int run)
    {
        if (font >= fonts.Count || !fonts.TryFace(font, out var face))
        {
            return;
        }

        var laidOut = TextLayout.Of(text, face, pixelSize, WrapWidth, _glyphs);
        drawer.Draw(
            RenderPass.Ui, _glyphs.AsSpan(0, laidOut.GlyphCount), font, pixelSize, this.OriginOf(run),
            TextColour);
    }

    private Vector2 OriginOf(int run)
    {
        var column = run / _runsAColumn;
        var within = run % _runsAColumn;
        return new Vector2(column * WrapWidth, (within + 1) * _rowStep);
    }
}
