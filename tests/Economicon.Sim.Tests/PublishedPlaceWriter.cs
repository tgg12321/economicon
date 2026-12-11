// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// The reader's side of a publication, which is what a presentation assembly writes: a row type of its own
/// in the numbers a frame draws from, and the writer that turns the sim's <see cref="Fixed64"/> and
/// <see cref="long"/> columns into them. This project sets no sim tier, so the floating point is allowed
/// here and nowhere in <c>Economicon.Sim</c> (design section 5, ECON0100).
/// </summary>
internal sealed class PublishedPlaceWriter : IPublicationWriter<PublishedPlace>
{
    internal const int EastColumn = 0;
    internal const int NorthColumn = 1;
    internal const int PeopleColumn = 2;

    /// <summary>How many columns the writer converted, and on which thread it last did.</summary>
    internal int ColumnsWritten { get; private set; }

    internal int LastWroteOnThread { get; private set; }

    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<PublishedPlace> rows)
    {
        this.Wrote();
        if (column == EastColumn)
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

    public void Write(int column, ReadOnlySpan<long> values, Span<PublishedPlace> rows)
    {
        this.Wrote();
        for (var row = 0; row < values.Length; row++)
        {
            // No cast: a long widens to a float on its own, rounding to the nearest and an exact half to
            // the even float, exactly as the conversion from a Fixed64 does.
            rows[row].People = values[row];
        }
    }

    /// <summary>Names the entity each row is of, which a publication of entities copies per table.</summary>
    public void Write(ReadOnlySpan<EntityId> ids, Span<PublishedPlace> rows)
    {
        this.Wrote();
        for (var row = 0; row < ids.Length; row++)
        {
            rows[row].Entity = ids[row];
        }
    }

    private void Wrote()
    {
        this.ColumnsWritten++;
        this.LastWroteOnThread = Environment.CurrentManagedThreadId;
    }
}
