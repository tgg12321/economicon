// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The reader's side of <c>publish-load</c>'s publication: the conversion of the sim's
/// <see cref="Fixed64"/> places into the floating point its rows hold, which runs inside the sim's own
/// <c>Publish</c> on the sim thread (design section 5). One call a column over a span of values, which is
/// the shape measured fastest (work/m4-publication/questions.md, A4).
/// </summary>
internal sealed class PublishLoadPlaceWriter : IPublicationWriter<PublishLoadPlace>
{
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<PublishLoadPlace> rows)
    {
        if (column == PublishLoadModule.EastColumn)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].East = (float)values[row];
            }

            return;
        }

        for (var row = 0; row < values.Length; row++)
        {
            rows[row].North = (float)values[row];
        }
    }

    /// <summary>
    /// Refused: the scenario publishes two fixed-point places and no count, so a column of counts is a
    /// publication this reader was not built for.
    /// </summary>
    public void Write(int column, ReadOnlySpan<long> values, Span<PublishLoadPlace> rows) =>
        throw new NotSupportedException(FormattableString.Invariant(
            $"Column {column} of publish-load's publication is a column of counts, and its rows hold two ")
            + "fixed-point places and nothing else.");

    /// <summary>Names the entity each row is of, which a publication of entities copies per table.</summary>
    public void Write(ReadOnlySpan<EntityId> ids, Span<PublishLoadPlace> rows)
    {
        for (var row = 0; row < ids.Length; row++)
        {
            rows[row].Entity = ids[row];
        }
    }
}
