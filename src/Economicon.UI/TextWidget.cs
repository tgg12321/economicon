// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The state of one widget of the <c>engine:text</c> kind: a run of text and how it last came out inside its
/// box. Text wraps at the width of the box the tree gave it, so text wider than its box takes more lines, and
/// whatever it still passes is clipped by the area the widget is drawn inside rather than shortened here.
/// </summary>
public sealed class TextWidget
{
    // The characters a text is built with room for beyond its own: a value filled into it and the digits a
    // number in it gains find them there. Taken when the widget is built, which a screen does off the frame.
    private const int SpareCharacters = 16;

    private readonly int _ownPixelSize;
    private readonly IFontFace _ownFace;
    private LaidOutGlyph[] _glyphs;
    private char[] _characters;
    private int _length;
    private string? _asText;
    private bool _stale = true;

    public TextWidget(string text, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelSize, TextLayout.LargestPixelSize);
        _characters = new char[text.Length + SpareCharacters];
        text.CopyTo(_characters);
        _length = text.Length;
        _asText = text;
        _glyphs = new LaidOutGlyph[_characters.Length];
        _ownPixelSize = pixelSize;
        _ownFace = face;
        Face = face;
        PixelSize = pixelSize;
    }

    /// <summary>
    /// What the widget says. Giving it other text has the next layout lay that text out. Text filled into a
    /// buffer reaches the widget as characters instead, and reading it back as a string builds one then.
    /// </summary>
    public string Text
    {
        get => _asText ??= new string(_characters.AsSpan(0, _length));
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (Say(value))
            {
                _asText = value;
            }
        }
    }

    /// <summary>
    /// The view model property this widget was bound to show, or null when nothing bound it. Set by the
    /// binding itself (<see cref="BoundValues{TView}.Shows(TextWidget, string, BoundText)"/>), so that a
    /// screen read as a tree says where each value came from without a screen repeating the name.
    /// </summary>
    public string? BoundTo { get; internal set; }

    public IFontFace Face { get; private set; }

    /// <summary>
    /// The size the text is laid out and drawn at: what the style of its widget asks for, or the size it was
    /// made with where no style asks.
    /// </summary>
    public int PixelSize { get; private set; }

    /// <summary>How the text came out in the last layout: its width, height, lines and glyphs.</summary>
    public LaidOutText LaidOut { get; private set; }

    internal ReadOnlySpan<LaidOutGlyph> Glyphs => _glyphs.AsSpan(0, LaidOut.GlyphCount);

    internal bool Stale => _stale;

    /// <summary>
    /// Has the widget say these characters, which it copies into a buffer of its own, and answers whether
    /// they differ from what it was saying. A value filled into a caller's buffer reaches a widget this way,
    /// so a text that changes every frame costs no string: nothing here allocates, and <see cref="Text"/>
    /// builds the string only if something reads it. The buffer doubles when it has to grow, so a widget
    /// whose text grows a character at a time settles at a size rather than taking one per step.
    /// </summary>
    public bool Say(ReadOnlySpan<char> characters)
    {
        if (characters.SequenceEqual(_characters.AsSpan(0, _length)))
        {
            return false;
        }

        if (_characters.Length < characters.Length)
        {
            _characters = new char[Math.Max(characters.Length, _characters.Length * 2)];
        }

        characters.CopyTo(_characters);
        _length = characters.Length;
        _asText = null;
        _stale = true;
        return true;
    }

    internal void MakeStale() => _stale = true;

    internal void WriteShownText(ShownText into, bool theStyleSizesIt) =>
        into.Add(_characters.AsSpan(0, _length), _ownPixelSize, theStyleSizesIt);

    /// <summary>
    /// Lays the text out at the size its style asks for and in the face its screen is drawn in, or at its own
    /// where there is none. A size or a face that moved makes the text stale, so the layout after a theme
    /// change lays it out again.
    /// </summary>
    internal void DrawAt(int? pixelSize, IFontFace? face)
    {
        var size = pixelSize ?? _ownPixelSize;
        var drawnIn = face ?? _ownFace;
        if (size == PixelSize && ReferenceEquals(drawnIn, Face))
        {
            return;
        }

        PixelSize = size;
        Face = drawnIn;
        _stale = true;
    }

    internal void LayOut(int wrapWidth)
    {
        if (_glyphs.Length < _length)
        {
            // As many as the characters' own buffer holds, which doubles: a counter that gains a digit then
            // takes no memory in the middle of a frame.
            _glyphs = new LaidOutGlyph[_characters.Length];
        }

        // A box narrower than a glyph still lays out: the text wraps at one character a line and is clipped.
        LaidOut = TextLayout.Of(
            _characters.AsSpan(0, _length), Face, PixelSize, Math.Max(1, wrapWidth), _glyphs);
        _stale = false;
    }
}
