// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Globalization;
using System.Text;

namespace Economicon.UI;

// Where the caret stands in the text a field holds: the steps it takes, the character boundaries those
// steps land on, and the pixels a position comes to. Nothing here changes the text.
public sealed partial class EditableText
{
    /// <summary>
    /// Moves the caret one step, extending the selection behind it or dropping it. A step that is not
    /// extending and had something selected lands on that end of the selection rather than one step past it,
    /// as every desktop field does.
    /// </summary>
    /// <param name="step">Which step.</param>
    /// <param name="extendingTheSelection">
    /// Whether the selection grows to where the caret lands, which is the step with Shift held.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="step"/> is not a caret step.</exception>
    public void Move(CaretStep step, bool extendingTheSelection)
    {
        var landsOn = step switch
        {
            CaretStep.Left => extendingTheSelection || !HasSelection
                ? CharacterBefore(_caret)
                : SelectionStart,
            CaretStep.Right => extendingTheSelection || !HasSelection
                ? CharacterAfter(_caret)
                : SelectionEnd,
            CaretStep.WordLeft => WordBefore(_caret),
            CaretStep.WordRight => WordAfter(_caret),
            CaretStep.ToTheStart => 0,
            CaretStep.ToTheEnd => _length,
            _ => throw new ArgumentOutOfRangeException(
                nameof(step), step, "That is not one of the caret's steps."),
        };

        _caret = landsOn;
        if (!extendingTheSelection)
        {
            _anchor = _caret;
        }
    }

    /// <summary>
    /// Puts the caret on the character boundary nearest <paramref name="xInPixels"/>, which is where a press
    /// in the field puts it, extending the selection behind it or dropping it.
    /// </summary>
    /// <param name="xInPixels">
    /// How far along the whole text the press landed, in pixels from the text's left edge rather than the
    /// field's: the caller adds how far the text is scrolled (<see cref="ScrollInPixels"/>).
    /// </param>
    /// <param name="face">The face the field's text is drawn in.</param>
    /// <param name="pixelSize">The pixel size it is drawn at.</param>
    /// <param name="extendingTheSelection">Whether the selection grows to where the caret lands.</param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is outside 1 to <see cref="TextLayout.LargestPixelSize"/>.
    /// </exception>
    public void PlaceTheCaretAt(int xInPixels, IFontFace face, int pixelSize, bool extendingTheSelection)
    {
        _caret = TheBoundaryNearest(xInPixels, face, pixelSize);
        if (!extendingTheSelection)
        {
            _anchor = _caret;
        }
    }

    /// <summary>
    /// Selects the whole of the word <paramref name="xInPixels"/> landed in, which is what a double click in
    /// the field does. The run of spaces between two words is a word of its own here, as it is to a caret
    /// step, so a double click on one selects the gap rather than a word beside it.
    /// </summary>
    /// <param name="xInPixels">Where the press landed, as <see cref="PlaceTheCaretAt"/> reads it.</param>
    /// <param name="face">The face the field's text is drawn in.</param>
    /// <param name="pixelSize">The pixel size it is drawn at.</param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is outside 1 to <see cref="TextLayout.LargestPixelSize"/>.
    /// </exception>
    public void SelectTheWordAt(int xInPixels, IFontFace face, int pixelSize)
    {
        var at = TheCharacterAt(xInPixels, face, pixelSize);
        var kind = KindAt(at);
        var from = at;
        while (from > 0 && KindAt(CharacterBefore(from)) == kind)
        {
            from = CharacterBefore(from);
        }

        var to = at;
        while (to < _length && KindAt(to) == kind)
        {
            to = CharacterAfter(to);
        }

        _anchor = from;
        _caret = to;
    }

    /// <summary>Selects the whole text and leaves the caret at its end.</summary>
    public void SelectAll()
    {
        _anchor = 0;
        _caret = _length;
    }

    /// <summary>
    /// Where the caret stands in pixels from the left edge of the whole text, before any scrolling. It is the
    /// pen after the characters before the caret, which is the only way from a character index to a pixel:
    /// see <see cref="TextLayout.PenAfter"/>.
    /// </summary>
    /// <param name="face">The face the field's text is drawn in.</param>
    /// <param name="pixelSize">The pixel size it is drawn at.</param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is outside 1 to <see cref="TextLayout.LargestPixelSize"/>.
    /// </exception>
    public int CaretInPixels(IFontFace face, int pixelSize) =>
        TextLayout.PenAfter(_text.AsSpan(0, _caret), face, pixelSize);

    /// <summary>
    /// Moves <see cref="ScrollInPixels"/> as little as it takes for the caret to be inside a field
    /// <paramref name="widthInPixels"/> wide, and never leaves a gap past the end of the text.
    /// </summary>
    /// <param name="face">The face the field's text is drawn in.</param>
    /// <param name="pixelSize">The pixel size it is drawn at.</param>
    /// <param name="widthInPixels">How wide the field shows text, 1 pixel or more.</param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is outside 1 to <see cref="TextLayout.LargestPixelSize"/>, or
    /// <paramref name="widthInPixels"/> is below 1.
    /// </exception>
    public void ScrollToShowTheCaret(IFontFace face, int pixelSize, int widthInPixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(widthInPixels, 1);

        var caret = CaretInPixels(face, pixelSize);
        var scroll = ScrollInPixels;
        if (caret - scroll > widthInPixels)
        {
            scroll = caret - widthInPixels;
        }

        if (caret < scroll)
        {
            scroll = caret;
        }

        // Text that no longer fills the field is drawn from its left edge: a field is never scrolled so far
        // that it shows empty space where the text has ended.
        var wholeText = TextLayout.PenAfter(Text, face, pixelSize);
        ScrollInPixels = Math.Clamp(scroll, 0, Math.Max(0, wholeText - widthInPixels));
    }

    // The character boundary a press landed nearest, which is the one the caret goes on: a press in the
    // left half of a character puts the caret before it and one in its right half puts it after. The pens of
    // every position are measured in one walk first (TextLayout.PenAfterEach), because measuring each prefix
    // on its own would walk the text once per boundary, and a press dragging a selection asks every frame.
    private int TheBoundaryNearest(int xInPixels, IFontFace face, int pixelSize)
    {
        var pens = PensOfEveryPosition(face, pixelSize);
        var nearest = 0;
        var distance = int.MaxValue;
        for (var at = 0; at <= _length; at = CharacterAfter(at))
        {
            var pen = Math.Abs(pens[at] - xInPixels);
            if (pen < distance)
            {
                distance = pen;
                nearest = at;
            }

            if (at == _length)
            {
                break;
            }
        }

        return nearest;
    }

    // The character a press landed inside, as the start of that character: the last one whose own pixels
    // reach past where the press was, and the last character of the text for a press past its end.
    private int TheCharacterAt(int xInPixels, IFontFace face, int pixelSize)
    {
        var pens = PensOfEveryPosition(face, pixelSize);
        var found = 0;
        for (var at = 0; at < _length; at = CharacterAfter(at))
        {
            found = at;
            if (pens[CharacterAfter(at)] > xInPixels)
            {
                break;
            }
        }

        return found;
    }

    // Where the pen stands after each position of the text, into the buffer the field was built with: one
    // walk of the text, so what reads it is a walk of the boundaries and not a measurement of each.
    private ReadOnlySpan<int> PensOfEveryPosition(IFontFace face, int pixelSize)
    {
        TextLayout.PenAfterEach(Text, face, pixelSize, _pens);
        return _pens.AsSpan(0, _length + 1);
    }

    // The character boundary before index, which is the start of the text element that index is inside or
    // ends. .NET answers the length of the next text element and not of the one before, so the elements are
    // walked from the start of the text; a field holds 256 units at most, so that walk is bounded by the
    // buffer rather than by the text's length.
    private int CharacterBefore(int index)
    {
        var at = 0;
        while (at < index)
        {
            var next = at + StringInfo.GetNextTextElementLength(Text[at..]);
            if (next >= index)
            {
                return at;
            }

            at = next;
        }

        return at;
    }

    private int CharacterAfter(int index) => index >= _length
        ? _length
        : Math.Min(_length, index + StringInfo.GetNextTextElementLength(Text[index..]));

    // From index, past the run of characters of its own kind and then past any spaces, which leaves the
    // caret on the start of the next word. Whole characters throughout, so a combining mark is never a word
    // boundary of its own.
    private int WordAfter(int index)
    {
        var at = index;
        var kind = KindAt(at);
        while (at < _length && kind != CharacterKind.Space && KindAt(at) == kind)
        {
            at = CharacterAfter(at);
        }

        while (at < _length && KindAt(at) == CharacterKind.Space)
        {
            at = CharacterAfter(at);
        }

        return at;
    }

    // Back over any spaces and then over the run of characters of one kind, which leaves the caret on the
    // start of the word before it.
    private int WordBefore(int index)
    {
        var at = index;
        while (at > 0 && KindAt(CharacterBefore(at)) == CharacterKind.Space)
        {
            at = CharacterBefore(at);
        }

        var kind = at > 0 ? KindAt(CharacterBefore(at)) : CharacterKind.Space;
        while (at > 0 && KindAt(CharacterBefore(at)) == kind)
        {
            at = CharacterBefore(at);
        }

        return at;
    }

    // What kind of character starts at index, which is what a word step compares. A word step walks whole
    // characters, so only the first code point of one is asked: a combining mark never decides a kind.
    private CharacterKind KindAt(int index)
    {
        if (index >= _length
            || Rune.DecodeFromUtf16(Text[index..], out var rune, out _) != OperationStatus.Done)
        {
            return CharacterKind.Other;
        }

        if (Rune.IsWhiteSpace(rune))
        {
            return CharacterKind.Space;
        }

        return Rune.IsLetterOrDigit(rune) ? CharacterKind.Word : CharacterKind.Other;
    }

    // What a word step tells characters apart by, as a desktop field does: a run of letters and digits is a
    // word, a run of anything else that is not a space is a word of its own, and spaces separate them.
    private enum CharacterKind
    {
        Space,
        Word,
        Other,
    }
}
