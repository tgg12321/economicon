// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using SampleBasePack;

namespace Economicon.Session.Tests;

/// <summary>
/// The reader's side of the sample scene's publication, which is what the sample's presentation assembly
/// will own: it turns the sim's fixed-point places into the floats a frame draws from and carries the two
/// counts across as they are.
/// </summary>
internal sealed class PublishedSceneWriter : IPublicationWriter<PublishedSceneFigure>
{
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

    public void Write(ReadOnlySpan<EntityId> ids, Span<PublishedSceneFigure> rows)
    {
        for (var row = 0; row < ids.Length; row++)
        {
            rows[row].Entity = ids[row];
        }
    }
}
