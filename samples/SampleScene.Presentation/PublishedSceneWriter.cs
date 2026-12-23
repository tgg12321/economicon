// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using SampleBasePack;

namespace SampleScene.Presentation;

/// <summary>
/// The reader's side of the sample scene's publication: it turns the sim's fixed-point places into the
/// floats a frame draws from and carries the two counts across as they are. The sim calls it inside the
/// copy, on the sim thread, so the conversion happens once a tick and never once a frame.
/// </summary>
public sealed class PublishedSceneWriter : IPublicationWriter<PublishedSceneFigure>
{
    /// <summary>Converts a tick's places into the floats a frame draws from.</summary>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<PublishedSceneFigure> rows)
    {
        if (column == SampleSceneModule.EastColumn)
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

    /// <summary>Carries a tick's figure numbers and tints across as the whole numbers they are.</summary>
    public void Write(int column, ReadOnlySpan<long> values, Span<PublishedSceneFigure> rows)
    {
        if (column == SampleSceneModule.KindColumn)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Kind = values[row];
            }

            return;
        }

        for (var row = 0; row < values.Length; row++)
        {
            rows[row].Tint = values[row];
        }
    }

    /// <summary>Records which entity each row is of.</summary>
    public void Write(ReadOnlySpan<EntityId> ids, Span<PublishedSceneFigure> rows)
    {
        for (var row = 0; row < ids.Length; row++)
        {
            rows[row].Entity = ids[row];
        }
    }
}
