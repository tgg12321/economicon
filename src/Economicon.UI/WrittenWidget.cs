// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;

namespace Economicon.UI;

/// <summary>
/// One widget as a pack wrote it, handed to its kind so the kind can build the state it keeps
/// (<see cref="WidgetType.StateFrom"/>): the properties the file set, where they were written, and where to
/// report a property the kind cannot use.
/// </summary>
public readonly record struct WrittenWidget
{
    /// <summary>The properties the layout file set on this widget.</summary>
    public required WidgetDef Written { get; init; }

    /// <summary>The def those properties were read from, which is where a fault about one points.</summary>
    public required BoundDef Def { get; init; }

    /// <summary>Where the kind reports a property it cannot use.</summary>
    public required ICollection<ContentError> Faults { get; init; }

    /// <summary>
    /// Reports a fault about one field of this widget, pointing at the value the file wrote where the loader
    /// kept its place and at the def itself where it did not.
    /// </summary>
    public void Report(string field, ContentErrorKind kind, string message)
    {
        ArgumentNullException.ThrowIfNull(field);
        Faults.Add(new ContentError(kind, ContentStage.Checks, Def.WhereOf(field) ?? Def.Where, message)
        {
            Ids = [Def.Id.ToString()],
        });
    }

    /// <summary>
    /// Reports a size in logical pixels this kind reads that the file left out, wrote under
    /// <paramref name="least"/> or wrote past what a whole number of pixels holds. A size the kind cannot do
    /// without is one of at least one pixel, so <paramref name="least"/> above zero is also what says the
    /// field has to be there at all; a size of <paramref name="least"/> zero the file left out is the no
    /// space at all it asked for. <paramref name="says"/> is the sentence a modder is given, which says what
    /// the kind does with the size. Reporting rather than answering, so a kind reading several sizes reports
    /// every one of them it cannot use in the same run.
    /// </summary>
    public void ReportASizeItCannotUse(string field, PixelsDef? written, int least, string says)
    {
        ArgumentNullException.ThrowIfNull(says);
        if (written is null)
        {
            if (least > 0)
            {
                // The field's name goes in the message, because a field the file never wrote has no place of
                // its own for the fault to point at: the def's own line is as close as it gets.
                Report(field, ContentErrorKind.MissingField, $"{says} This widget is written with no '{field}'.");
            }

            return;
        }

        if (written.Pixels >= least && written.Pixels <= int.MaxValue)
        {
            return;
        }

        Report(
            field,
            ContentErrorKind.FieldOutOfRange,
            string.Format(
                CultureInfo.InvariantCulture,
                "{0} It is written as {1} to {2} logical pixels, and this one is {3}.",
                says,
                least,
                int.MaxValue,
                written.Pixels));
    }
}
