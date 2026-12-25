// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// What an input method is still composing, which a player of Japanese, Chinese or Korean sees before any of
/// it is text. The field holds it in its own buffer, as the characters it will become, and remembers where it
/// put them: the system sends the whole composition again whenever it changes, so each one replaces the last,
/// and the text the method finally commits arrives as ordinary typed text over the top of it.
/// </summary>
public sealed partial class EditableText
{
    // Where the composition sits in the text and how long it is, or -1 when nothing is being composed. It is
    // real text in the buffer, so the field lays it out, scrolls to it and draws it with no second path.
    private int _composingFrom = -1;
    private int _composingLength;

    /// <summary>
    /// Whether an input method is composing in this field now. What it is composing is in <see cref="Text"/>
    /// while it lasts, so a game's view that wants committed text alone waits for this to be false.
    /// </summary>
    public bool IsComposing => _composingFrom >= 0;

    /// <summary>What is being composed, and empty while nothing is.</summary>
    public ReadOnlySpan<char> Composition =>
        IsComposing ? _text.AsSpan(_composingFrom, _composingLength) : [];

    /// <summary>
    /// Where in <see cref="Text"/> the composition begins, in UTF-16 units, and zero while nothing is being
    /// composed: what a field marks the composed characters under the text by.
    /// </summary>
    public int ComposingFrom => IsComposing ? _composingFrom : 0;

    /// <summary>
    /// Puts an input method's composition in the field in place of whatever it last composed, which is how
    /// every one of its events arrives: the method sends the whole of what it has so far each time. Empty
    /// text ends the composition and leaves nothing of it behind.
    /// </summary>
    /// <param name="text">The composition so far, as the method sent it.</param>
    /// <param name="caret">
    /// Where in the composition new typing goes, counted in characters as the method counts them, or -1 when
    /// it said nothing, which leaves the caret after the whole of it.
    /// </param>
    /// <returns>The UTF-16 units refused for want of room, 0 when all of it went in.</returns>
    /// <exception cref="ArgumentException"><paramref name="text"/> is this field's own buffer.</exception>
    public int Compose(ReadOnlySpan<char> text, int caret)
    {
        AbandonTheComposition();
        if (text.IsEmpty)
        {
            return 0;
        }

        var from = _caret;
        var refused = Insert(text);
        _composingFrom = from;
        _composingLength = _caret - from;

        // The method counts its caret in characters and not in UTF-16 units ("The start cursor is the
        // position, in UTF-8 characters, where new typing will be inserted into the editing text",
        // SDL_TextEditingEvent), so it is stepped over whole characters of what actually went in: a field
        // with no room left for the whole composition keeps the caret at the end of what did.
        if (caret >= 0)
        {
            PlaceTheCaretThatManyCharactersIntoTheComposition(caret);
        }

        return refused;
    }

    // That many characters along from where the composition begins, each a whole character as every caret
    // position in a field is: a caret never lands inside a character of several units or between one and a
    // mark of its own.
    private void PlaceTheCaretThatManyCharactersIntoTheComposition(int characters)
    {
        var composed = _composingFrom + _composingLength;
        var at = _composingFrom;
        for (var character = 0; character < characters && at < composed; character++)
        {
            at = CharacterAfter(at);
        }

        _caret = Math.Min(at, composed);
        _anchor = _caret;
    }

    /// <summary>
    /// Takes what is being composed back out of the field, leaving the caret where the composition began.
    /// Losing the keyboard does this, so a field the player has left holds no half-composed text, and so does
    /// the text a method commits: the commit arrives as typed text over the composition it replaces.
    /// </summary>
    public void AbandonTheComposition()
    {
        if (!IsComposing)
        {
            return;
        }

        var from = _composingFrom;
        var length = _composingLength;
        ForgetTheComposition();

        // Nothing is selected afterwards: what a method is composing was never a selection of the player's,
        // and TakeOut leaves the caret where the run it took out began.
        TakeOut(from, length);
    }

    // Forgets a composition instead of taking it out of the text, which is what a view showing a value needs:
    // the text the method was composing in is gone, so the run an abandon would take out is not there any
    // more and taking it out would cut into the value the view put in.
    private void ForgetTheComposition()
    {
        _composingFrom = -1;
        _composingLength = 0;
    }
}
