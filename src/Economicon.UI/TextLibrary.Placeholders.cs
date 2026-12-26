// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The two halves of the placeholder format: parsing a wording into literal parts and slots once, when it
/// loads, and filling those slots from code into a buffer the caller owns. Filling copies spans and reads no
/// braces, so a frame fills a text without allocating anything.
/// </summary>
public sealed partial class TextLibrary
{
    private const char SlotOpens = '{';

    private const char SlotCloses = '}';

    // What separates a placeholder's name from the places it shows, as a .NET format string separates a
    // value from its format: '{price:2}' is the price to two decimal places.
    private const char PlacesFollow = ':';

    /// <summary>
    /// Writes the text of <paramref name="number"/> into <paramref name="into"/>, with each
    /// <c>{name}</c> replaced by the value of that name among <paramref name="values"/>, and answers how many
    /// characters it wrote. A value that is a number is written by the <see cref="NumberText"/> of the
    /// language in use. A slot no value names is written out with its braces, so a wording the code does
    /// not fill is visible rather than silent. A result longer than <paramref name="into"/> is cut to fit and
    /// counted in <see cref="CutTexts"/>.
    /// </summary>
    /// <param name="number">A number <see cref="NumberOf"/> answered.</param>
    /// <param name="into">The characters to write into, which the caller owns and reuses.</param>
    /// <param name="values">What to fill the wording's placeholders with.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="number"/> is no number this library gave.</exception>
    public int Fill(int number, Span<char> into, params ReadOnlySpan<TextValue> values)
    {
        if (number < 0)
        {
            var askedFor = Volatile.Read(ref _askedForIds);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(~number, askedFor.Length, nameof(number));
            return Cut(askedFor[~number], into);
        }

        var loaded = Volatile.Read(ref _loaded);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(number, loaded.Ids.Length, nameof(number));

        var parts = WordingOf(loaded, number);
        return parts.IsDefault
            ? Cut(loaded.Ids[number], into)
            : Filled(parts, into, values, NumberTextOf(loaded));
    }

    /// <summary>
    /// The parts a wording is made of, or nothing when it is no wording: a placeholder the wording never
    /// closes, an empty one, and a lone closing brace are each reported with the pack, file and line.
    /// </summary>
    private static ImmutableArray<TextPart> TheParts(
        BoundDef def, string written, ICollection<ContentError> faults)
    {
        var parts = ImmutableArray.CreateBuilder<TextPart>();
        var literal = new StringBuilder();
        var at = 0;
        while (at < written.Length)
        {
            var character = written[at];
            if (character is not (SlotOpens or SlotCloses))
            {
                literal.Append(character);
                at++;
                continue;
            }

            // A brace of the wording's own is written doubled, as in a .NET format string, so a wording that
            // shows braces needs no escape character a def file would have to escape again.
            if (at + 1 < written.Length && written[at + 1] == character)
            {
                literal.Append(character);
                at += 2;
                continue;
            }

            if (TheSlotAt(def, written, at, faults) is not { } slot)
            {
                return default;
            }

            if (literal.Length > 0)
            {
                parts.Add(new TextPart(literal.ToString(), IsSlot: false));
                literal.Clear();
            }

            parts.Add(new TextPart(slot.Name, IsSlot: true, slot.Places));
            at = slot.After;
        }

        if (literal.Length > 0)
        {
            parts.Add(new TextPart(literal.ToString(), IsSlot: false));
        }

        return parts.ToImmutable();
    }

    // The placeholder that starts at <paramref name="at"/>, or nothing when what starts there is no
    // placeholder: a lone closing brace, one the wording never closes, or one naming nothing.
    private static (string Name, int Places, int After)? TheSlotAt(
        BoundDef def, string written, int at, ICollection<ContentError> faults)
    {
        if (written[at] == SlotCloses)
        {
            faults.Add(MalformedPlaceholder(
                def,
                written,
                "a closing brace with no placeholder open before it. Write '}}' for a brace of the wording's "
                    + "own."));
            return null;
        }

        var closes = written.IndexOf(SlotCloses, at + 1);
        if (closes < 0)
        {
            faults.Add(MalformedPlaceholder(
                def, written, "a placeholder the wording never closes. Write '{{' for a brace of its own."));
            return null;
        }

        var inside = written[(at + 1)..closes];
        var splits = inside.IndexOf(PlacesFollow, StringComparison.Ordinal);
        var name = splits < 0 ? inside : inside[..splits];
        if (name.Length == 0 || name.Contains(SlotOpens, StringComparison.Ordinal))
        {
            faults.Add(MalformedPlaceholder(
                def,
                written,
                $"'{{{inside}}}' is no placeholder: a placeholder names a value between its braces, and holds "
                    + "no brace of its own."));
            return null;
        }

        if (splits < 0)
        {
            return (name, Fixed64.EveryPlace, closes + 1);
        }

        if (ThePlacesOf(def, written, inside, inside[(splits + 1)..], faults) is not { } places)
        {
            return null;
        }

        return (name, places, closes + 1);
    }

    // The count of places after the colon. A fixed-point value has ten places and no more, so anything else
    // is a wording the pack got wrong and the load says so rather than the screen showing a stray digit.
    private static int? ThePlacesOf(
        BoundDef def,
        string written,
        string inside,
        string after,
        ICollection<ContentError> faults)
    {
        if (int.TryParse(after, NumberStyles.None, CultureInfo.InvariantCulture, out var places)
            && places <= Fixed64.MostPlaces)
        {
            return places;
        }

        faults.Add(MalformedPlaceholder(
            def,
            written,
            $"'{{{inside}}}' is no placeholder: what follows the colon is how many decimal places a "
                + $"fixed-point value shows, which is 0 to {Fixed64.MostPlaces}."));
        return null;
    }

    private static ContentError MalformedPlaceholder(BoundDef def, string written, string reason) =>
        Fault(def, ValueField, ContentErrorKind.MalformedPlaceholder, $"'{written}' holds {reason}");

    private int Filled(
        ImmutableArray<TextPart> parts,
        Span<char> into,
        scoped ReadOnlySpan<TextValue> values,
        NumberText numbers)
    {
        // One buffer for every number of this text, outside the loop: a stackalloc inside one would take its
        // own room per part and so grow the stack with the wording.
        Span<char> number = stackalloc char[LongestNumberText];
        var written = 0;
        var fits = true;
        foreach (var part in parts)
        {
            if (!part.IsSlot)
            {
                fits &= Copy(part.Text, into, ref written);
                continue;
            }

            if (ValueOf(values, part.Text) is not { } value)
            {
                fits &= Copy("{", into, ref written);
                fits &= Copy(part.Text, into, ref written);
                fits &= Copy("}", into, ref written);
                continue;
            }

            // The places are the wording's, not the code's: what fills a slot says what the number is, and
            // the wording around it says how exact it reads.
            fits &= value.Text is { } text
                ? Copy(text, into, ref written)
                : numbers(value.Number with { Places = part.Places }, number, out var digits)
                    && Copy(number[..digits], into, ref written);
        }

        return fits ? written : WasCut(into, written);
    }

    private static TextValue? ValueOf(scoped ReadOnlySpan<TextValue> values, string name)
    {
        foreach (var value in values)
        {
            if (string.Equals(value.Name, name, StringComparison.Ordinal))
            {
                return value;
            }
        }

        return null;
    }

    private static bool Copy(ReadOnlySpan<char> from, Span<char> into, ref int written)
    {
        var room = into.Length - written;
        if (from.Length <= room)
        {
            from.CopyTo(into[written..]);
            written += from.Length;
            return true;
        }

        from[..room].CopyTo(into[written..]);
        written += room;
        return false;
    }

    private int Cut(string text, Span<char> into)
    {
        var written = 0;
        return Copy(text, into, ref written) ? written : WasCut(into, written);
    }

    // A result that did not fit is cut where the buffer ends, never in the middle of a character written as
    // a surrogate pair, and counted so a game can see that a buffer or a wording wants looking at.
    private int WasCut(Span<char> into, int written)
    {
        Interlocked.Increment(ref _cutTexts);
        return written > 0 && char.IsHighSurrogate(into[written - 1]) ? written - 1 : written;
    }
}
