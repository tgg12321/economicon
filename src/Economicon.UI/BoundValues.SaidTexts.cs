// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The texts the widgets of one screen say by ID, and what fills their placeholders. A widget names its text
/// once, at setup: the ID is resolved to the number the library reads it by, and each placeholder's name to
/// the index of the bound property that fills it, so a frame reads versions and numbers and never a name. A
/// text is filled again only when a value it holds was published, or when the wordings themselves changed.
/// </summary>
public sealed partial class BoundValues<TView>
{
    /// <summary>
    /// How many characters a said text is filled into: one buffer serves every text of the screen, since a
    /// frame fills them one at a time. The room a whole wording gets wherever it is written, so a wording
    /// past it is cut to fit and counted in <see cref="TextLibrary.CutTexts"/> whichever way it was read.
    /// </summary>
    internal const int CharactersPerSaidText = TextLibrary.CharactersPerWording;

    private char[] _filling = [];
    private SaidText[] _said = [];
    private int _saidCount;

    // What one placeholder is filled with, read through the reader the screen bound for it. One delegate per
    // placeholder, made at setup, so filling reads a value without looking its name up again.
    private delegate TextValue SlotValue();

    /// <summary>
    /// Has <paramref name="widget"/> say the text of <paramref name="text"/> in the language in use,
    /// starting with the wording it has now. A placeholder of the wording is filled by naming it to one of
    /// the <c>Fills</c> methods; one nothing names is said with its braces, so a wording the screen does not
    /// fill is visible rather than silent.
    /// </summary>
    /// <param name="widget">The widget to say it, which a button, a check box or a tab gives as its label.</param>
    /// <param name="texts">The library the wordings were loaded into.</param>
    /// <param name="text">The <c>pack:name</c> of the text, as a wording def's <c>text</c> field writes it.</param>
    public void Says(TextWidget widget, TextLibrary texts, NamespacedId text)
    {
        ArgumentNullException.ThrowIfNull(widget);
        ArgumentNullException.ThrowIfNull(texts);
        if (_filling.Length == 0)
        {
            _filling = new char[CharactersPerSaidText];
        }

        Room(ref _said, _saidCount);
        var said = new SaidText(widget, texts, text);
        _said[_saidCount++] = said;
        Refill(said);
    }

    /// <summary>
    /// Fills the <c>{name}</c> of what <paramref name="widget"/> says from the text property of that name.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The widget says no text, or the view model has no text property of that name.
    /// </exception>
    public void Fills(TextWidget widget, string name, BoundText from)
    {
        ArgumentNullException.ThrowIfNull(widget);
        ArgumentNullException.ThrowIfNull(from);
        var index = PropertyOf(name, BoundKind.Text, "a placeholder");
        FilledBy(widget, index, () => new TextValue(name, from(index)));
    }

    /// <summary>
    /// Fills the <c>{name}</c> of what <paramref name="widget"/> says with the wording content gives the
    /// <c>pack:name</c> that text property holds, so a screen whose reading is an ID shows what the packs
    /// call it and never the ID itself. An ID no pack words is written as it stands, and so is a value that
    /// is no ID at all, which is what a reading holds before anything has been read into it.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The widget says no text, or the view model has no text property of that name.
    /// </exception>
    public void FillsWithTheWordingOf(TextWidget widget, string name, BoundText from)
    {
        ArgumentNullException.ThrowIfNull(widget);
        ArgumentNullException.ThrowIfNull(from);
        var texts = SaidBy(widget).Texts;
        var index = PropertyOf(name, BoundKind.Text, "a placeholder");
        FilledBy(widget, index, () => new TextValue(name, TheWordingOf(texts, from(index))));
    }

    /// <summary>
    /// Fills the <c>{name}</c> of what <paramref name="widget"/> says from the whole-number property of that
    /// name, written as the language in use writes a number.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The widget says no text, or the view model has no whole-number property of that name.
    /// </exception>
    public void Fills(TextWidget widget, string name, BoundWhole from)
    {
        ArgumentNullException.ThrowIfNull(widget);
        ArgumentNullException.ThrowIfNull(from);
        var index = PropertyOf(name, BoundKind.Whole, "a placeholder");
        FilledBy(widget, index, () => TextValue.Of(name, from(index)));
    }

    /// <summary>
    /// Fills the <c>{name}</c> of what <paramref name="widget"/> says from the fixed-point property of that
    /// name, written as the language in use writes a number.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The widget says no text, or the view model has no fixed-point property of that name.
    /// </exception>
    public void Fills(TextWidget widget, string name, BoundFixedPoint from)
    {
        ArgumentNullException.ThrowIfNull(widget);
        ArgumentNullException.ThrowIfNull(from);
        var index = PropertyOf(name, BoundKind.FixedPoint, "a placeholder");
        FilledBy(widget, index, () => TextValue.Of(name, from(index)));
    }

    /// <summary>
    /// Fills every said text again and answers how many widgets that wrote into: what a screen does when the
    /// language in use or the loaded wordings were replaced, which no version of a bound value reports.
    /// </summary>
    public int Reword()
    {
        var written = 0;
        for (var at = 0; at < _saidCount; at++)
        {
            var said = _said[at];

            // Asked for again: a load that replaced the wordings may read this text by another number.
            said.Number = said.Texts.NumberOf(said.Id);
            written += Refill(said) ? 1 : 0;
        }

        return written;
    }

    private int RefilledTexts()
    {
        var written = 0;
        for (var at = 0; at < _saidCount; at++)
        {
            var said = _said[at];
            if (WasPublishedInto(said))
            {
                written += Refill(said) ? 1 : 0;
            }
        }

        return written;
    }

    // Whether any value this text fills was published since it was last filled. The version of every one of
    // them is taken, not only up to the first that moved, so the next frame sees none of them moved.
    private bool WasPublishedInto(SaidText said)
    {
        var published = false;
        for (var slot = 0; slot < said.SlotCount; slot++)
        {
            ref var filled = ref said.Slots[slot];
            var version = _view.VersionOf(filled.Index);
            if (version == filled.Version)
            {
                continue;
            }

            filled.Version = version;
            published = true;
        }

        return published;
    }

    // Each placeholder's value is read into the array the fill reads, so a frame fills a text without taking
    // an array or a string of its own: the characters go to the widget, which keeps them in a buffer.
    private bool Refill(SaidText said)
    {
        for (var slot = 0; slot < said.SlotCount; slot++)
        {
            said.Values[slot] = said.Slots[slot].Read();
        }

        var written = said.Texts.Fill(said.Number, _filling, said.Values.AsSpan(0, said.SlotCount));
        return said.Widget.Say(_filling.AsSpan(0, written));
    }

    // What an ID-valued reading reads as: the wording its pack gives that ID. A value that is no 'pack:name'
    // is written as it stands rather than refused, because a reading is read on the frame thread and a
    // screen must draw before a run has read anything into it.
    private static string TheWordingOf(TextLibrary texts, string value) =>
        NamespacedId.ReasonItIsNotAnId(value) is null ? texts.Wording(new NamespacedId(value)) : value;

    private void FilledBy(TextWidget widget, int index, SlotValue read)
    {
        var said = SaidBy(widget);
        Room(ref said.Slots, said.SlotCount);
        if (said.Values.Length < said.Slots.Length)
        {
            Array.Resize(ref said.Values, said.Slots.Length);
        }

        said.Slots[said.SlotCount++] = new FilledSlot(index, _view.VersionOf(index), read);
        Refill(said);
    }

    private SaidText SaidBy(TextWidget widget)
    {
        for (var at = 0; at < _saidCount; at++)
        {
            if (ReferenceEquals(_said[at].Widget, widget))
            {
                return _said[at];
            }
        }

        throw new ArgumentException(
            "That widget says no text of this screen's: a placeholder is filled on a widget that names a "
                + "text by ID.",
            nameof(widget));
    }

    private sealed class SaidText(TextWidget widget, TextLibrary texts, NamespacedId text)
    {
        internal readonly TextWidget Widget = widget;
        internal readonly TextLibrary Texts = texts;
        internal readonly NamespacedId Id = text;
        internal FilledSlot[] Slots = [];
        internal TextValue[] Values = [];
        internal int SlotCount;
        internal int Number = texts.NumberOf(text);
    }

    private struct FilledSlot(int index, int version, SlotValue read)
    {
        internal readonly int Index = index;
        internal readonly SlotValue Read = read;
        internal int Version = version;
    }
}
