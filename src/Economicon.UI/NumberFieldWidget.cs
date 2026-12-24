// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The state of one widget of the <c>engine:number-field</c> kind: a text field whose text is read as one of
/// the engine's exact numbers, inside the range the field was built with. The player types freely, as in any
/// field; what he typed is read after every edit, and a text that is not a number the range holds leaves the
/// field refused (<see cref="Refusal"/>) with what he typed still in it.
/// </summary>
/// <remarks>
/// The number is read from the text and never the other way round: nothing rewrites what the player is in
/// the middle of typing, so a field holding <c>-</c> on the way to <c>-5</c> is refused for that one keypress
/// and reads again as soon as the digit lands.
/// </remarks>
public sealed class NumberFieldWidget : TextFieldWidget
{
    /// <summary>
    /// How many UTF-16 units a number field holds unless its builder says otherwise. The longest value takes
    /// <see cref="NumberRange.LongestText"/> characters, and the rest is room to type a number too large to
    /// hold, which the field has to be able to refuse rather than silently not take.
    /// </summary>
    public const int MostCharactersANumberFieldHolds = 32;

    private readonly NumberRange _range;

    // The revision of the text the number below was read from, so that a frame that reads the refusal reads
    // the text again only when an edit has moved it.
    private int _readAt = -1;
    private NumberRefusal _refusal;
    private long _value;

    /// <summary>A field holding the numbers of <paramref name="range"/>.</summary>
    /// <param name="face">The face its text is laid out and drawn in.</param>
    /// <param name="pixelSize">The pixel size it is drawn at.</param>
    /// <param name="range">The values it holds.</param>
    /// <param name="mostCharacters">
    /// How many UTF-16 units it holds, from <see cref="NumberRange.LongestText"/> to
    /// <see cref="EditableText.MostCharactersAFieldHolds"/>.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="pixelSize"/> is outside 1 to <see cref="TextLayout.LargestPixelSize"/>, or
    /// <paramref name="mostCharacters"/> is outside the range above.
    /// </exception>
    public NumberFieldWidget(
        IFontFace face,
        int pixelSize,
        NumberRange range,
        int mostCharacters = MostCharactersANumberFieldHolds)
        : base(face, pixelSize, AtLeastTheLongestValue(mostCharacters))
        => _range = range;

    /// <summary>The values this field holds.</summary>
    public NumberRange Range => _range;

    /// <summary>
    /// Why what the field holds is not a number of its range, and <see cref="NumberRefusal.None"/> while it
    /// is one. Read after every edit, so a frame that draws the field reads this and marks it.
    /// </summary>
    public NumberRefusal Refusal
    {
        get
        {
            ReadTheText();
            return _refusal;
        }
    }

    /// <summary>
    /// The whole number the field's text reads as, and the last number the field read while
    /// <see cref="Refusal"/> says the text is refused: a view submits the value it reads here once the field
    /// is no longer refused. A value the view showed is always read, so a field edited into nonsense still
    /// answers the number it was last given.
    /// </summary>
    /// <exception cref="InvalidOperationException">The field's range is not of whole numbers.</exception>
    public long WholeNumber => ValueOfTheKind(NumberKind.WholeNumber);

    /// <summary>
    /// The fixed-point step the field holds, and the last one it held while it is refused.
    /// </summary>
    /// <exception cref="InvalidOperationException">The field's range is not of steps.</exception>
    public Fixed64 Step => Fixed64.FromRaw(ValueOfTheKind(NumberKind.Step));

    // A refused number is marked by the field's own face, so the kind that draws every field asks here.
    internal override bool Refused => Refusal != NumberRefusal.None;

    /// <summary>
    /// Shows <paramref name="value"/> in its plain text, as the game's view does when it puts a value in:
    /// the caret goes to the end and the field reads as unchanged.
    /// </summary>
    /// <exception cref="InvalidOperationException">The field's range is not of whole numbers.</exception>
    public void ShowTheWholeNumber(long value) => ShowTheValue(NumberKind.WholeNumber, value);

    /// <summary>Shows <paramref name="value"/> in its plain text, as above.</summary>
    /// <exception cref="InvalidOperationException">The field's range is not of steps.</exception>
    public void ShowTheStep(Fixed64 value) => ShowTheValue(NumberKind.Step, value.Raw);

    // A field shorter than the longest value of its kind could not be given one to show, so the shortest a
    // number field may be is that length.
    private static int AtLeastTheLongestValue(int mostCharacters)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(mostCharacters, NumberRange.LongestText);
        return mostCharacters;
    }

    private void ShowTheValue(NumberKind kind, long value)
    {
        ThrowIfNotItsKind(kind);
        Span<char> text = stackalloc char[NumberRange.LongestText];
        Editable.Show(text[.._range.Write(value, text)]);

        // Read at once, so the value the view just put in is the one the field falls back on while the
        // player has it halfway edited into something that is not a number yet.
        ReadTheText();
    }

    private long ValueOfTheKind(NumberKind kind)
    {
        ThrowIfNotItsKind(kind);
        ReadTheText();
        return _value;
    }

    // The text as the number it names, read once per edit of the text. A refused text leaves the last value
    // that read where it was: a view holds the number the player last had right.
    private void ReadTheText()
    {
        if (_readAt == Editable.Revision)
        {
            return;
        }

        _refusal = _range.Read(Editable.Text, out var value);
        if (_refusal == NumberRefusal.None)
        {
            _value = value;
        }

        _readAt = Editable.Revision;
    }

    private void ThrowIfNotItsKind(NumberKind kind)
    {
        if (_range.Kind != kind)
        {
            throw new InvalidOperationException(
                $"This field holds {_range.Kind} values, so it cannot be read or shown as {kind}.");
        }
    }
}
