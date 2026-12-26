// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The state of one widget of the <c>engine:text-field</c> kind: the text it holds and everything the
/// keyboard does to it (<see cref="Editable"/>), the face that text is drawn in, and whether it can be typed
/// in at all. The game's view puts a value in with <see cref="EditableText.Show"/> and reads it back out
/// once <see cref="EditableText.Changed"/> says the player has edited it.
/// </summary>
/// <remarks>
/// The text, the glyphs it was laid out into and the buffer behind them are all allocated when the field is
/// built, so typing into it and drawing it allocate nothing.
/// </remarks>
public class TextFieldWidget
{
    private readonly LaidOutGlyph[] _glyphs;
    private readonly IFontFace _ownFace;

    private int _glyphCount;
    private int _laidOutRevision = -1;
    private int _laidOutCaret = -1;
    private int _laidOutWidth = -1;

    /// <summary>A field holding at most <paramref name="mostCharacters"/> UTF-16 units.</summary>
    /// <param name="face">The face its text is laid out and drawn in.</param>
    /// <param name="pixelSize">The pixel size it is drawn at.</param>
    /// <param name="mostCharacters">
    /// How many UTF-16 units it holds, from 1 to <see cref="EditableText.MostCharactersAFieldHolds"/>.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is outside 1 to <see cref="TextLayout.LargestPixelSize"/>, or
    /// <paramref name="mostCharacters"/> is outside 1 to
    /// <see cref="EditableText.MostCharactersAFieldHolds"/>.
    /// </exception>
    public TextFieldWidget(
        IFontFace face, int pixelSize, int mostCharacters = EditableText.MostCharactersAFieldHolds)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfLessThan(pixelSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelSize, TextLayout.LargestPixelSize);
        _ownFace = face;
        Face = face;
        PixelSize = pixelSize;
        Editable = new EditableText(mostCharacters);
        _glyphs = new LaidOutGlyph[mostCharacters];
    }

    /// <summary>The text the field holds, the caret, the selection and every edit the keyboard makes.</summary>
    public EditableText Editable { get; }

    public IFontFace Face { get; private set; }

    public int PixelSize { get; }

    /// <summary>
    /// Whether the field can be typed in. A disabled one takes neither the pointer nor the keyboard, so it
    /// shows no caret and is drawn in its own colours.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Whether a press is dragging a selection out of this field now: true from the press until the button
    /// comes up, and false again the moment the field loses the keyboard, so a selection is never still
    /// being dragged in a field the player has left.
    /// </summary>
    public bool IsSelecting { get; private set; }

    internal ReadOnlySpan<LaidOutGlyph> Glyphs => _glyphs.AsSpan(0, _glyphCount);

    // Whether what the field holds is refused, which the kind that draws it marks the field's face by. A
    // text field refuses nothing: its text is its value. A number field reads a number out of that text and
    // answers here (NumberFieldWidget.Refused).
    internal virtual bool Refused => false;

    /// <summary>
    /// How wide the whole text came out, in logical units: where the pen stood after it, which is the width
    /// the glyphs of the run cover however far left of the field the scroll puts its start.
    /// </summary>
    internal int TextWidth { get; private set; }

    /// <summary>Where the last press landed, for telling a double click from two presses.</summary>
    internal long? PressedAtMilliseconds { get; private set; }

    internal void StartSelecting(long atMilliseconds)
    {
        IsSelecting = true;
        PressedAtMilliseconds = atMilliseconds;
    }

    internal void StopSelecting() => IsSelecting = false;

    // Stale when the text has moved, when the caret has moved, or when the field is a different width than
    // it was: the first lays the glyphs out again and the other two put the caret back in view.
    internal bool Stale(int width) =>
        _laidOutRevision != Editable.Revision
        || _laidOutCaret != Editable.Caret
        || _laidOutWidth != width;

    /// <summary>
    /// Lays the text out in the face its screen is drawn in, or in the field's own where there is none, and
    /// brings the caret into view.
    /// </summary>
    internal void LayOut(int width, IFontFace? face)
    {
        var drawnIn = face ?? _ownFace;
        if (!ReferenceEquals(drawnIn, Face))
        {
            Face = drawnIn;
            MakeStale();
        }

        if (_laidOutRevision != Editable.Revision)
        {
            // A field is one line: it is laid out at exactly the width its text comes to, which is a width no
            // wrap can be taken at, rather than at the width of its box, which the text may well pass.
            var text = Editable.Text;
            TextWidth = TextLayout.PenAfter(text, Face, PixelSize);
            _glyphCount = TextLayout.Of(text, Face, PixelSize, Math.Max(1, TextWidth), _glyphs).GlyphCount;
            _laidOutRevision = Editable.Revision;
        }

        Editable.ScrollToShowTheCaret(Face, PixelSize, Math.Max(1, width));
        _laidOutCaret = Editable.Caret;
        _laidOutWidth = width;
    }

    internal void MakeStale() => _laidOutRevision = -1;
}
