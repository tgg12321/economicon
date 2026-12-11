// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The pen <see cref="TextLayout"/> walks along: where the next glyph goes, what the current line and the
/// current word have come to, and the caller's glyph buffer. A word's glyphs go straight into that buffer and
/// slide left if the word turns out not to fit, so no glyph is measured twice and nothing is allocated.
/// </summary>
internal ref struct TextPen
{
    /// <summary>No glyph went before, so the next one is not kerned: it starts a line.</summary>
    private const int NoGlyph = -1;

    private readonly IFontFace _face;
    private readonly int _pixelSize;
    private readonly int _wrapWidth;
    private readonly int _lineHeight;
    private readonly int _missingGlyph;
    private readonly Span<LaidOutGlyph> _glyphs;

    private int _written;
    private int _penX;
    private int _baseline;
    private int _lines;
    private int _width;
    private int _lineWidth;
    private int _previousGlyph;
    private int _missingGlyphs;
    private bool _anyLine;

    // Where the word being laid out began, so that it can move to the next line whole.
    private int _wordStart;
    private int _wordStartPenX;
    private int _wordGlyphs;
    private int _widthBeforeWord;
    private bool _inWord;

    public TextPen(
        IFontFace face, int pixelSize, int lineHeight, int wrapWidth, Span<LaidOutGlyph> glyphs)
    {
        _face = face;
        _pixelSize = pixelSize;
        _wrapWidth = wrapWidth;
        _lineHeight = lineHeight;
        _missingGlyph = face.MissingGlyph;
        _glyphs = glyphs;
        _baseline = face.Metrics(pixelSize).Ascent;
        _previousGlyph = NoGlyph;
    }

    /// <summary>
    /// Lays out one code point's glyph, wrapping first if it would pass the width. False where the glyph
    /// needs a buffer entry and the caller's buffer is full; the caller reports that, so the pen's state
    /// after it is of no use.
    /// </summary>
    public bool Place(int glyph, bool isSpace)
    {
        _anyLine = true;
        if (glyph == _missingGlyph)
        {
            _missingGlyphs++;
        }

        var metrics = _face.MetricsOf(glyph, _pixelSize);
        var kerning = _previousGlyph == NoGlyph ? 0 : _face.Kerning(_previousGlyph, glyph, _pixelSize);

        // A space never wraps and never adds to a line's width: "spaces at the end of a line are ordinarily
        // not measured for fit" (UAX #14, the SP class). It ends the word before it and moves the pen, and
        // nothing is drawn for it even where the face has no glyph of its own for a space.
        if (isSpace)
        {
            _penX += kerning + metrics.Advance;
            _previousGlyph = glyph;
            _inWord = false;
            return true;
        }

        if (!_inWord)
        {
            StartWord(_penX + kerning);
        }

        if (_penX + kerning + metrics.Advance > _wrapWidth)
        {
            kerning = Wrap(kerning, metrics.Advance);
        }

        _penX += kerning;

        // A glyph with no coverage - a space, or whatever else the face draws nothing for - takes no room in
        // the caller's buffer, so the buffer holds what a renderer has to draw and nothing else.
        if (metrics.Width > 0 && metrics.Height > 0)
        {
            if (_written == _glyphs.Length)
            {
                return false;
            }

            _glyphs[_written++] = new LaidOutGlyph(glyph, _penX, _baseline);
        }

        _penX += metrics.Advance;
        _lineWidth = _penX;
        _previousGlyph = glyph;
        _wordGlyphs++;
        return true;
    }

    /// <summary>Ends the line here, whatever is on it: the text held a line break.</summary>
    public void Break()
    {
        _anyLine = true;
        FinishLine(_lineWidth);
        StartLine();
    }

    /// <summary>Closes the last line and reports what the whole run came to.</summary>
    public LaidOutText Finish()
    {
        if (!_anyLine)
        {
            return new LaidOutText(_pixelSize, 0, 0, 0, 0, 0);
        }

        FinishLine(_lineWidth);
        return new LaidOutText(_pixelSize, _width, _lines * _lineHeight, _lines, _written, _missingGlyphs);
    }

    // The glyph about to be placed does not fit the line. Its word moves to the next line if anything
    // precedes it on this one; if it still does not fit, the word breaks between glyphs. Returns the kerning
    // to place the glyph with, which is dropped wherever the glyph ends up starting a line.
    private int Wrap(int kerning, int advance)
    {
        if (_wordStartPenX > 0)
        {
            if (_wordGlyphs == 0)
            {
                // The word has no glyph yet, so this one starts the next line and keeps no kerning against
                // the space or the word before it.
                FinishLine(_widthBeforeWord);
                StartLine();
                StartWord(0);
                kerning = 0;
            }
            else
            {
                MoveWordToTheNextLine();
            }
        }

        if (_penX + kerning + advance <= _wrapWidth || _wordGlyphs == 0)
        {
            return kerning;
        }

        // The word is wider than the width even on a line of its own, so it breaks between glyphs. UAX #14
        // leaves that to the layout: "Emergency line breaking behavior usually also allows line breaks
        // anywhere on the line if a legal line break cannot be found" (section 6.1).
        FinishLine(_lineWidth);
        StartLine();
        StartWord(0);
        return 0;
    }

    // Every glyph of the word so far slides left by where the word began and down to the new line. Its
    // positions are then exactly what laying the word out at the left edge would have given, because every
    // advance and kerning the face reports is a whole pixel, so nothing rounds twice.
    private void MoveWordToTheNextLine()
    {
        var shift = _wordStartPenX;
        FinishLine(_widthBeforeWord);
        for (var index = _wordStart; index < _written; index++)
        {
            _glyphs[index] = _glyphs[index] with { X = _glyphs[index].X - shift, Y = _baseline };
        }

        _penX -= shift;
        _lineWidth = _penX;
        _wordStartPenX = 0;
        _widthBeforeWord = 0;
    }

    private void FinishLine(int finishedWidth)
    {
        if (finishedWidth > _width)
        {
            _width = finishedWidth;
        }

        _lines++;
        _baseline += _lineHeight;
    }

    private void StartLine()
    {
        _penX = 0;
        _lineWidth = 0;
        _previousGlyph = NoGlyph;
        _inWord = false;
        _wordStart = _written;
        _wordStartPenX = 0;
        _wordGlyphs = 0;
        _widthBeforeWord = 0;
    }

    private void StartWord(int startPenX)
    {
        _inWord = true;
        _wordStart = _written;
        _wordStartPenX = startPenX;
        _wordGlyphs = 0;
        _widthBeforeWord = _lineWidth;
    }
}
