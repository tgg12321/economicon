// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using Economicon.Platform;

namespace Economicon.UI;

/// <summary>
/// The text a field holds and everything the keyboard does to it: where the caret stands, what is selected,
/// what typing, deleting, the caret steps and the clipboard leave behind, and how far the text is scrolled so
/// the caret stays in view. It knows nothing of widgets or of a window, so it is tested and driven without
/// either; the text field puts it on a screen.
/// </summary>
/// <remarks>
/// <para>
/// The buffer is allocated once, when the field is built, and never grows: a field is a presentation value
/// the player types into, not a document, and a fixed buffer is what keeps typing free of allocation.
/// </para>
/// <para>
/// Every caret position is a character boundary in the sense .NET's text elements give that word: a character
/// outside the basic plane is two UTF-16 units and one step, and a character with combining marks of its own
/// is one step over all of them. The pixels a caret position comes to are
/// <see cref="TextLayout.PenAfter"/>'s, because the glyphs layout writes carry no character index
/// (work/m5-keyboard-text-entry/progress.md, T5).
/// </para>
/// </remarks>
public sealed partial class EditableText
{
    /// <summary>
    /// The most UTF-16 units any field may hold, which bounds the one buffer it allocates (goal.md,
    /// *Decisions already made*: "a field holds at most 256 UTF-16 units").
    /// </summary>
    public const int MostCharactersAFieldHolds = 256;

    private readonly char[] _text;

    // Where the pen stands after each position of the text, worked out whenever a press asks where in the
    // text it landed. Allocated with the field, like the text itself, so that answering a drag allocates
    // nothing.
    private readonly int[] _pens;

    private int _length;
    private int _caret;
    private int _revision;

    // The end of the selection the caret moved away from: equal to the caret when nothing is selected.
    private int _anchor;

    /// <summary>A field holding at most <paramref name="mostCharacters"/> UTF-16 units.</summary>
    /// <param name="mostCharacters">
    /// How many UTF-16 units it holds, from 1 to <see cref="MostCharactersAFieldHolds"/>.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="mostCharacters"/> is outside 1 to <see cref="MostCharactersAFieldHolds"/>.
    /// </exception>
    public EditableText(int mostCharacters)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(mostCharacters, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(mostCharacters, MostCharactersAFieldHolds);

        _text = new char[mostCharacters];
        _pens = new int[mostCharacters + 1];
    }

    /// <summary>How many UTF-16 units this field holds at most.</summary>
    public int MostCharacters => _text.Length;

    /// <summary>The text it holds now, which is good until the next edit.</summary>
    public ReadOnlySpan<char> Text => _text.AsSpan(0, _length);

    /// <summary>How many UTF-16 units that text is.</summary>
    public int Length => _length;

    /// <summary>
    /// Whether the player has changed the text since the game's view last took the change
    /// (<see cref="TakeTheChange"/>). Putting a value in with <see cref="Show"/> is the view's own doing and
    /// leaves this alone, so a view reads this to know when it has something to submit.
    /// </summary>
    public bool Changed { get; private set; }

    /// <summary>Where the caret stands, as a UTF-16 index into <see cref="Text"/>.</summary>
    public int Caret => _caret;

    /// <summary>Whether anything is selected.</summary>
    public bool HasSelection => _caret != _anchor;

    /// <summary>What is selected, and empty when nothing is.</summary>
    public ReadOnlySpan<char> SelectedText => _text.AsSpan(SelectionStart, SelectionLength);

    /// <summary>
    /// How far left the text is drawn, in pixels, so that a field narrower than its text still shows the
    /// caret. Zero means the text starts at the field's left edge.
    /// </summary>
    public int ScrollInPixels { get; private set; }

    /// <summary>
    /// How many times the text itself has moved, which is how a widget kind that draws it knows a layout of
    /// its glyphs is stale: a kind lays the text out again when this is not the number it last laid out.
    /// The caret and the selection are read live every frame, so neither counts here.
    /// </summary>
    public int Revision => _revision;

    /// <summary>Where the selection starts, as a UTF-16 index, which the field reads to draw it.</summary>
    internal int SelectionFrom => SelectionStart;

    /// <summary>Where it ends.</summary>
    internal int SelectionTo => SelectionEnd;

    private int SelectionStart => Math.Min(_caret, _anchor);

    private int SelectionEnd => Math.Max(_caret, _anchor);

    private int SelectionLength => SelectionEnd - SelectionStart;

    /// <summary>
    /// Puts <paramref name="text"/> in place of everything the field held, as the game's view does when it
    /// shows a value: the caret is left at the end, nothing is selected, and the field reads as unchanged.
    /// What does not fit is refused, as it is when it is typed. Anything an input method was composing goes
    /// with the text it was composing in, so what the method commits next arrives on the end of the value.
    /// </summary>
    /// <param name="text">The value to show.</param>
    /// <returns>The UTF-16 units refused for want of room, 0 when all of it went in.</returns>
    public int Show(ReadOnlySpan<char> text)
    {
        ForgetTheComposition();
        _length = 0;
        _caret = 0;
        _anchor = 0;
        var refused = Insert(text);
        Changed = false;
        return refused;
    }

    /// <summary>
    /// Says the game's view has taken the change: <see cref="Changed"/> reads false again until the player
    /// edits the text once more. The text itself is left as it is.
    /// </summary>
    public void TakeTheChange() => Changed = false;

    /// <summary>
    /// Puts back the line a field was holding when its screen was built again from a layout read again: the
    /// characters, where the caret stood in them, and whether the game's view has yet to take the change.
    /// What <see cref="Show"/> does for a value the view shows, this does for one the player typed, which is
    /// why it keeps the change rather than clearing it.
    /// </summary>
    internal void PutBackWhatWasTyped(ReadOnlySpan<char> text, int caret, bool changed)
    {
        Show(text);
        _caret = Math.Min(caret, _length);
        _anchor = _caret;
        Changed = changed;
    }

    /// <summary>
    /// Puts <paramref name="text"/> in where the caret stands, in place of whatever is selected, and answers
    /// how many of its UTF-16 units the field had no room for. What fits goes in and the rest is refused
    /// whole: once one character is refused so is everything after it, so the text never arrives scrambled.
    /// Line breaks are dropped, because a field shows one line.
    /// </summary>
    /// <param name="text">What to put in: typed text, a composition, or what a paste brought.</param>
    /// <returns>The UTF-16 units refused for want of room, 0 when all of it went in.</returns>
    public int Insert(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
        {
            return 0;
        }

        // Putting the field's own buffer back into itself would read characters the shift had already moved.
        // Nothing asks it to, and a clear refusal is better than text that quietly comes out scrambled.
        if (text.Overlaps(_text))
        {
            throw new ArgumentException(
                "A field cannot be given its own text to put in: copy it out of the field first.",
                nameof(text));
        }

        DeleteTheSelection();

        var refused = 0;
        var full = false;
        var at = 0;
        while (at < text.Length)
        {
            // A single-line field strips line breaks out of what is put in it, as the HTML specification has
            // a one-line text input do ("Value sanitization algorithm: Strip newlines from the value"): the
            // text around them is kept, so nothing else the person pasted is lost.
            if (text[at] is '\n' or '\r')
            {
                at++;
                continue;
            }

            var characters = Rune.DecodeFromUtf16(text[at..], out _, out var decoded) == OperationStatus.Done
                ? decoded
                : 1;
            if (full || _length + characters > _text.Length)
            {
                // Half a character is not a character: where one unit is left and the character needs two,
                // neither half goes in.
                full = true;
                refused += characters;
            }
            else
            {
                PutIn(text.Slice(at, characters));
            }

            at += characters;
        }

        return refused;
    }

    /// <summary>
    /// Takes the selection, or the character before the caret when nothing is selected, which is Backspace.
    /// A character of several UTF-16 units goes whole, marks and all.
    /// </summary>
    public void DeleteBack()
    {
        if (HasSelection)
        {
            DeleteTheSelection();
            return;
        }

        var from = CharacterBefore(_caret);
        TakeOut(from, _caret - from);
    }

    /// <summary>
    /// Takes the selection, or the character after the caret when nothing is selected, which is Delete.
    /// A character of several UTF-16 units goes whole, marks and all.
    /// </summary>
    public void DeleteForward()
    {
        if (HasSelection)
        {
            DeleteTheSelection();
            return;
        }

        TakeOut(_caret, CharacterAfter(_caret) - _caret);
    }

    /// <summary>
    /// Puts the selection on <paramref name="clipboard"/>, leaving the text as it is. A field with nothing
    /// selected copies nothing and leaves the clipboard alone.
    /// </summary>
    /// <param name="clipboard">The host's clipboard.</param>
    /// <exception cref="ArgumentNullException"><paramref name="clipboard"/> is null.</exception>
    public void Copy(Clipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(clipboard);

        if (HasSelection)
        {
            clipboard.WriteText(SelectedText.ToString());
        }
    }

    /// <summary>
    /// Puts the selection on <paramref name="clipboard"/> and takes it out of the field. A field with nothing
    /// selected cuts nothing.
    /// </summary>
    /// <param name="clipboard">The host's clipboard.</param>
    /// <exception cref="ArgumentNullException"><paramref name="clipboard"/> is null.</exception>
    public void Cut(Clipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(clipboard);

        if (HasSelection)
        {
            clipboard.WriteText(SelectedText.ToString());
            DeleteTheSelection();
        }
    }

    /// <summary>
    /// Puts what is on <paramref name="clipboard"/> in where the caret stands, as <see cref="Insert"/> does,
    /// and answers how many UTF-16 units the field had no room for.
    /// </summary>
    /// <param name="clipboard">The host's clipboard.</param>
    /// <returns>The UTF-16 units refused for want of room, 0 when all of it went in.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="clipboard"/> is null.</exception>
    public int Paste(Clipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(clipboard);

        return Insert(clipboard.ReadText());
    }

    private void PutIn(ReadOnlySpan<char> character)
    {
        Array.Copy(_text, _caret, _text, _caret + character.Length, _length - _caret);
        character.CopyTo(_text.AsSpan(_caret));
        _length += character.Length;
        _caret += character.Length;
        _anchor = _caret;
        Edited();
    }

    private void DeleteTheSelection() => TakeOut(SelectionStart, SelectionLength);

    private void TakeOut(int from, int characters)
    {
        if (characters == 0)
        {
            return;
        }

        Array.Copy(_text, from + characters, _text, from, _length - from - characters);
        _length -= characters;
        _caret = from;
        _anchor = from;
        Edited();
    }

    // Both marks a frame's layout has to see again and the change the game's view is waiting for: the text
    // itself moved, which is the only thing that is a change to the view, and the only thing a new layout of
    // the glyphs is needed for.
    private void Edited()
    {
        Changed = true;
        _revision++;
    }

}
