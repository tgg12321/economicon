// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The state of one widget of the <c>engine:text</c> kind: a run of text and how it last came out inside its
/// box. Text wraps at the width of the box the tree gave it, so text wider than its box takes more lines, and
/// whatever it still passes is clipped by the area the widget is drawn inside rather than shortened here.
/// </summary>
public sealed class TextWidget
{
    private LaidOutGlyph[] _glyphs;
    private string _text;
    private bool _stale = true;

    public TextWidget(string text, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelSize, TextLayout.LargestPixelSize);
        _text = text;
        _glyphs = new LaidOutGlyph[text.Length];
        Face = face;
        PixelSize = pixelSize;
    }

    /// <summary>What the widget says. Giving it other text has the next layout lay that text out.</summary>
    public string Text
    {
        get => _text;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (string.Equals(value, _text, StringComparison.Ordinal))
            {
                return;
            }

            _text = value;
            _stale = true;
        }
    }

    /// <summary>
    /// The view model property this widget was bound to show, or null when nothing bound it. Set by the
    /// binding itself (<see cref="BoundValues{TView}.Shows(TextWidget, string, BoundText)"/>), so that a
    /// screen read as a tree says where each value came from without a screen repeating the name.
    /// </summary>
    public string? BoundTo { get; internal set; }

    public IFontFace Face { get; }

    public int PixelSize { get; }

    /// <summary>How the text came out in the last layout: its width, height, lines and glyphs.</summary>
    public LaidOutText LaidOut { get; private set; }

    internal ReadOnlySpan<LaidOutGlyph> Glyphs => _glyphs.AsSpan(0, LaidOut.GlyphCount);

    internal bool Stale => _stale;

    internal void MakeStale() => _stale = true;

    internal void LayOut(int wrapWidth)
    {
        if (_glyphs.Length < _text.Length)
        {
            _glyphs = new LaidOutGlyph[_text.Length];
        }

        // A box narrower than a glyph still lays out: the text wraps at one character a line and is clipped.
        LaidOut = TextLayout.Of(_text, Face, PixelSize, Math.Max(1, wrapWidth), _glyphs);
        _stale = false;
    }
}
