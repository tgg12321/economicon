// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A reader's writer that also writes a store of the sim. A publication is handed no store, no system
/// context and no world, so nothing it is given can reach one; this smuggles a store in through the
/// writer's own constructor, which is what a test needs to show the world's check on declared access
/// refusing the write anyway (work/m4-publication/progress.md, T5).
/// </summary>
internal sealed class StoreWritingPlaceWriter(TableStore store) : IPublicationWriter<PublishedPlace>
{
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<PublishedPlace> rows) =>
        store.Write<long>(PlacesModule.PeopleColumn)[0] = 1;

    public void Write(int column, ReadOnlySpan<long> values, Span<PublishedPlace> rows) =>
        store.Write<long>(PlacesModule.PeopleColumn)[0] = 1;

    public void Write(ReadOnlySpan<EntityId> ids, Span<PublishedPlace> rows) =>
        store.Write<long>(PlacesModule.PeopleColumn)[0] = 1;
}
