// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// Reading the values a style def writes as text: a colour, an ID, a size, a padding and a choice. Each
/// answers nothing and reports the pack, file and line of the value when the text is not one, so one load
/// lists everything wrong with a pack rather than the first thing.
/// </summary>
public sealed partial class ThemeLibrary
{
    /// <summary>
    /// The colour <paramref name="written"/> holds, or nothing when it is no colour: <c>#rrggbb</c> or
    /// <c>#rrggbbaa</c>, in upper or lower case. A colour with alpha is premultiplied here, because every
    /// colour the engine draws with is (<see cref="Rgba"/>) while a colour picker and a style file show the
    /// straight channels.
    /// </summary>
    internal static Rgba? ColourOf(string written)
    {
        ArgumentNullException.ThrowIfNull(written);

        if (written.Length is not (OpaqueColourLength or ColourWithAlphaLength) || written[0] != ColourMark)
        {
            return null;
        }

        Span<byte> channels = [0, 0, 0, Opaque];
        for (var at = 0; at < (written.Length - 1) / 2; at++)
        {
            if (!byte.TryParse(
                written.AsSpan(1 + (at * 2), 2),
                NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture,
                out var channel))
            {
                return null;
            }

            channels[at] = channel;
        }

        var alpha = channels[3];
        return new Rgba(
            Premultiplied(channels[0], alpha), Premultiplied(channels[1], alpha), Premultiplied(channels[2], alpha),
            alpha);
    }

    // The same nearest-byte premultiplication the PNG decoder and the mesh materials use, so a colour
    // written in a style and one read from a picture come out the same.
    private static byte Premultiplied(byte channel, byte alpha) => (byte)(((channel * alpha) + 127) / 255);

    private static Rgba? TheColour(
        BoundDef def, string field, string? written, ICollection<ContentError> faults)
    {
        if (written is null)
        {
            return null;
        }

        if (ColourOf(written) is { } colour)
        {
            return colour;
        }

        faults.Add(Fault(
            def,
            field,
            ContentErrorKind.WrongFieldType,
            $"'{written}' is no colour. A colour is written as '#rrggbb', or as '#rrggbbaa' when it is not "
                + "opaque, in hexadecimal digits."));
        return null;
    }

    private static NamespacedId TheId(
        BoundDef def, string field, string written, ICollection<ContentError> faults)
    {
        if (NamespacedId.ReasonItIsNotAnId(written) is not { } reason)
        {
            return new NamespacedId(written);
        }

        faults.Add(Fault(
            def,
            field,
            ContentErrorKind.WrongFieldType,
            $"'{written}' is no '{field}': it is named 'pack:name', and {reason}."));
        return default;
    }

    private static string? TheStyleClass(BoundDef def, string? written, ICollection<ContentError> faults)
    {
        if (written is null || written.Length > 0)
        {
            return written;
        }

        faults.Add(Fault(
            def,
            StyleClassField,
            ContentErrorKind.WrongFieldType,
            "A style class is a name, and this one is empty. Leave the field out to style the widget type "
                + "itself rather than a class of it."));
        return null;
    }

    private static int? ThePixels(
        BoundDef def, string field, PixelsDef? written, ICollection<ContentError> faults) =>
        written is null ? null : TheSize(def, $"{field}.pixels", written.Pixels, faults);

    // A font size is bounded by the glyphs that can be rasterized at it, not only by what a layout can count
    // in pixels: text larger than this is a job for distance fields (TextLayout.LargestPixelSize), and text
    // at no size at all has no glyphs.
    private static int? TheFontSize(BoundDef def, PixelsDef? written, ICollection<ContentError> faults)
    {
        var reported = faults.Count;
        var pixels = ThePixels(def, FontSizeField, written, faults);
        if (faults.Count > reported || pixels is not { } size)
        {
            return null;
        }

        if (size is >= 1 and <= TextLayout.LargestPixelSize)
        {
            return size;
        }

        faults.Add(Fault(
            def,
            $"{FontSizeField}.pixels",
            ContentErrorKind.FieldOutOfRange,
            FormattableString.Invariant(
                $"{size} is no font size in pixels. A style sets a font size from 1 to {TextLayout.LargestPixelSize}.")));
        return null;
    }

    // A time a style sets is bounded the way a size is: far past any wait a player would sit through, and
    // small enough to stay an int of milliseconds.
    private static int? TheMilliseconds(
        BoundDef def, MillisecondsDef? written, ICollection<ContentError> faults)
    {
        if (written is null)
        {
            return null;
        }

        if (written.Milliseconds is >= 0 and <= LongestDelay)
        {
            return (int)written.Milliseconds;
        }

        faults.Add(Fault(
            def,
            $"{DelayField}.milliseconds",
            ContentErrorKind.FieldOutOfRange,
            FormattableString.Invariant(
                $"{written.Milliseconds} is no delay in milliseconds. A style sets one from 0 to {LongestDelay}.")));
        return null;
    }

    private static Padding? ThePadding(BoundDef def, PaddingDef? written, ICollection<ContentError> faults)
    {
        if (written is null)
        {
            return null;
        }

        var reported = faults.Count;
        var padding = new Padding(
            TheSize(def, $"{PaddingField}.left", written.Left, faults),
            TheSize(def, $"{PaddingField}.top", written.Top, faults),
            TheSize(def, $"{PaddingField}.right", written.Right, faults),
            TheSize(def, $"{PaddingField}.bottom", written.Bottom, faults));

        return faults.Count > reported ? null : padding;
    }

    private static int TheSize(BoundDef def, string field, long written, ICollection<ContentError> faults)
    {
        if (written is >= 0 and <= LargestSize)
        {
            return (int)written;
        }

        faults.Add(Fault(
            def,
            field,
            ContentErrorKind.FieldOutOfRange,
            FormattableString.Invariant(
                $"{written} is no size in pixels. A size a style sets is from 0 to {LargestSize}.")));
        return 0;
    }

    // A choice is written as the name of one of the engine's own values in lower case, taken from the values
    // themselves so the set a file may write and the set the code has can never drift apart.
    private static TChoice? TheChoice<TChoice>(
        BoundDef def, string field, string? written, ICollection<ContentError> faults)
        where TChoice : struct, Enum
    {
        if (written is null)
        {
            return null;
        }

        foreach (var choice in Enum.GetValues<TChoice>())
        {
            if (string.Equals(NameOf(choice), written, StringComparison.Ordinal))
            {
                return choice;
            }
        }

        faults.Add(Fault(
            def,
            field,
            ContentErrorKind.WrongFieldType,
            $"'{written}' is no '{field}' the engine names. It is one of: {string.Join(", ", Named<TChoice>())}."));
        return null;
    }

    // The one spelling of a choice: what a style file writes and what the resolved theme's JSON writes back.
    internal static string NameOf<TChoice>(TChoice choice)
        where TChoice : struct, Enum => Enum.GetName(choice)!.ToLowerInvariant();

    private static IEnumerable<string> Named<TChoice>()
        where TChoice : struct, Enum => Enum.GetValues<TChoice>().Select(NameOf);

    private static ContentError Fault(BoundDef def, string field, ContentErrorKind kind, string message) =>
        new(kind, ContentStage.Checks, def.WhereOf(field) ?? def.Where, message)
        {
            Ids = [def.Id.ToString()],
        };
}
