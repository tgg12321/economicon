// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.UI.Tests;

/// <summary>
/// The CPU part of the <c>text-load</c> scene: a screen of readouts laid out and looked up every frame, with
/// no renderer behind it. 20,000 glyphs are on screen and 2,000 of them - the digits of 500 counts - change
/// every frame, which is the shape the goal's budget is written against (work/m4-text/goal.md,
/// <c>Performance</c>; the numbers behind the shape are in work/m4-text/progress.md, T6).
/// </summary>
/// <remarks>
/// Every buffer is made once here, so a frame lays text out, looks its glyphs up and does nothing else. The
/// fonts are read and the glyphs rasterized on a thread of their own, as the engine asks
/// (design section 4.2).
/// </remarks>
internal sealed class TextLoadScene
{
    /// <summary>The glyphs on screen every frame.</summary>
    public const int Glyphs = 20_000;

    /// <summary>The glyphs that are a different glyph every frame: the digits of the counts.</summary>
    public const int ChangingGlyphs = 2_000;

    /// <summary>The body text's size: at 16 pixels, 20,000 glyphs is a 2560 x 1440 screen nearly full.</summary>
    public const int BodySize = 16;

    /// <summary>The headings' size.</summary>
    public const int HeadingSize = 24;

    /// <summary>Rows of a label and a count, in the body font.</summary>
    public const int Rows = 500;

    /// <summary>Section headings, in the heading font.</summary>
    public const int Headings = 25;

    /// <summary>The digits of one row's count, every one of them a different digit each frame.</summary>
    public const int DigitGlyphs = 4;

    /// <summary>The letters of one row's label.</summary>
    public const int LabelGlyphs = 34;

    /// <summary>The letters of one heading.</summary>
    public const int HeadingGlyphs = 40;

    // The width the panel wraps at: a row fits on one line and a heading takes two, so a frame walks both
    // the plain path and the one that moves a word down to the next line.
    private const int WrapWidth = 420;

    // Letters are grouped into words of this many, so the text has break opportunities where real text has
    // them and a word is never wider than the wrapping width.
    private const int LettersAWord = 8;

    // The engine's own per-frame rasterizing budget (work/m4-text/progress.md, T5), and a page that holds
    // every glyph the scene uses: 62 letters and 10 digits at each of two sizes.
    private const int PixelBudgetPerFrame = 65_536;
    private const int PageSize = 512;
    private const int Padding = 1;

    private const int BodyFont = 0;
    private const int HeadingFont = 1;

    // Both cases, so the atlas holds the letters a label is written in whichever case they fall in.
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

    private readonly FontFiles _files = new();
    private readonly FontLibrary _fonts;
    private readonly GlyphAtlas _atlas;
    private readonly GlyphSupply _supply;

    // One flat buffer for the rows and one for the headings, each row or heading a fixed-length run in it.
    // Only a row's last DigitGlyphs characters are written again, by the frame that changes its count.
    private readonly char[] _rowText;
    private readonly char[] _headingText;
    private readonly int _rowChars;
    private readonly int _headingChars;
    private readonly int _labelChars;

    // One run's glyphs, reused by every run: the longest run is a heading, and a buffer as long as the text
    // is always enough (TextLayout.Of).
    private readonly LaidOutGlyph[] _glyphs;

    public TextLoadScene(JsonLinesLogger logger)
    {
        _fonts = new FontLibrary(_files.Read, BoxFonts.LargestFontBytes, logger);
        _fonts.Register(new NamespacedId("testpack:body"), _files.OfABoxFont());
        _fonts.Register(new NamespacedId("testpack:heading"), _files.OfABoxFont());
        _atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        _supply = new GlyphSupply(_atlas, _fonts, PixelBudgetPerFrame, logger);

        _labelChars = LabelGlyphs + SpacesAmong(LabelGlyphs) + 1;
        _rowChars = _labelChars + DigitGlyphs;
        _headingChars = HeadingGlyphs + SpacesAmong(HeadingGlyphs);
        _rowText = TextOf(Rows, _rowChars, LabelGlyphs);
        _headingText = TextOf(Headings, _headingChars, HeadingGlyphs);
        _glyphs = new LaidOutGlyph[Math.Max(_rowChars, _headingChars)];
    }

    /// <summary>What the atlas can say about itself after the last frame.</summary>
    public AtlasStatistics Statistics => _supply.Statistics;

    /// <summary>The glyphs the last frame laid out, which is <see cref="Glyphs"/> once the fonts are read.</summary>
    public int GlyphsLaidOut { get; private set; }

    /// <summary>The glyphs the last frame found in the atlas, ready to draw.</summary>
    public int GlyphsFound { get; private set; }

    /// <summary>
    /// The count row <paramref name="row"/> shows in frame <paramref name="frame"/>: four digits, every one
    /// of them a different digit from the frame before, so each of the 500 rows changes all four of its
    /// glyphs every frame.
    /// </summary>
    public static int CountFor(int frame, int row)
    {
        // The leading digit walks 1 to 9, so the count is four digits wide in every frame.
        var thousands = 1 + (((frame + row) % 9) + 9) % 9;
        return (1000 * thousands)
            + (100 * Digit(frame + (3 * row) + 1))
            + (10 * Digit(frame + (5 * row) + 2))
            + Digit(frame + (7 * row) + 3);
    }

    /// <summary>Reads both fonts, on a thread of its own as the library asks.</summary>
    public void ReadTheFonts()
    {
        var loading = new ThreadOfItsOwn(() => _fonts.Load());
        loading.Join();
    }

    /// <summary>
    /// Runs frames until the atlas holds every glyph the scene draws, so a measured frame is one whose
    /// glyphs are all cached. The rasterizing runs on a thread of its own each time.
    /// </summary>
    public void FillTheAtlas()
    {
        for (var frame = 0; frame < Glyphs; frame++)
        {
            RunFrame(frame);
            if (Statistics.Pending == 0 && GlyphsFound == Glyphs)
            {
                return;
            }

            var rasterizing = new ThreadOfItsOwn(() => _supply.Rasterize());
            rasterizing.Join();
        }

        throw new InvalidOperationException("The scene's glyphs never all reached the atlas.");
    }

    /// <summary>
    /// One frame on the frame thread: every row's count written again, every heading and row laid out, and
    /// every glyph looked up. Allocates nothing.
    /// </summary>
    public void RunFrame(int frame)
    {
        _supply.StartFrame();
        GlyphsLaidOut = 0;
        GlyphsFound = 0;

        for (var heading = 0; heading < Headings; heading++)
        {
            Draw(_headingText.AsSpan(heading * _headingChars, _headingChars), HeadingFont, HeadingSize);
        }

        for (var row = 0; row < Rows; row++)
        {
            var text = _rowText.AsSpan(row * _rowChars, _rowChars);
            if (!CountFor(frame, row).TryFormat(
                    text[_labelChars..], out var digits, provider: CultureInfo.InvariantCulture)
                || digits != DigitGlyphs)
            {
                throw new InvalidOperationException(
                    FormattableString.Invariant(
                        $"Row {row}'s count in frame {frame} is not {DigitGlyphs} digits wide."));
            }

            Draw(text, BodyFont, BodySize);
        }
    }

    private static int Digit(int of) => ((of % 10) + 10) % 10;

    // A space after every whole word but the last, so the run's characters are its letters and its spaces.
    private static int SpacesAmong(int letters) => (letters - 1) / LettersAWord;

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

    private void Draw(ReadOnlySpan<char> text, int font, int pixelSize)
    {
        if (!_fonts.TryFace(font, out var face))
        {
            return;
        }

        var laidOut = TextLayout.Of(text, face, pixelSize, WrapWidth, _glyphs);
        GlyphsLaidOut += laidOut.GlyphCount;
        for (var index = 0; index < laidOut.GlyphCount; index++)
        {
            if (_supply.TryGet(font, pixelSize, _glyphs[index].Glyph, out _))
            {
                GlyphsFound++;
            }
        }
    }
}
