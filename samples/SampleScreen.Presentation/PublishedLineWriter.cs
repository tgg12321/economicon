// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace SampleScreen.Presentation;

/// <summary>
/// The reader's side of the sample screen's publication: it turns the sim's fixed-point readings into the
/// floats a frame draws from and carries the line numbers across as they are. The sim calls it inside the
/// copy, on the sim thread, so the conversion happens once a tick and never once a frame.
/// </summary>
public sealed class PublishedLineWriter : IPublicationWriter<PublishedLine>
{
    /// <summary>Converts a tick's readings into the floats a frame draws from.</summary>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<PublishedLine> rows)
    {
        for (var row = 0; row < values.Length; row++)
        {
            rows[row].Reading = (float)values[row];
        }
    }

    /// <summary>Carries a tick's line numbers across as the whole numbers they are.</summary>
    public void Write(int column, ReadOnlySpan<long> values, Span<PublishedLine> rows)
    {
        for (var row = 0; row < values.Length; row++)
        {
            rows[row].Number = values[row];
        }
    }

    /// <summary>Records which entity each row is of.</summary>
    public void Write(ReadOnlySpan<EntityId> ids, Span<PublishedLine> rows)
    {
        for (var row = 0; row < ids.Length; row++)
        {
            rows[row].Entity = ids[row];
        }
    }
}
