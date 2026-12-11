// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module registers a publication under an ID and a view subscribes to that ID, and the world copies the
/// publications a view subscribed to and nothing else, at the tick boundary (design section 4.2). The
/// reader's own rows and its own conversion are what the copy writes into, so no float is named in
/// <c>Economicon.Sim</c>.
/// </summary>
public class WorldPublicationTests
{
    private const int Buffers = PublicationHandover<PublishedPlace>.MinimumBufferCount;

    [Test]
    public void Advance_WithAViewSubscribed_HandsItTheColumnsTheTickLeft()
    {
        using var host = new WorldHost();
        var world = host.Build([new PlacesModule()]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        world.Subscribe(PlacesModule.View, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));

        world.Advance();

        Assert.That(handover.TryTake(out var taken), Is.True);
        Assert.That(taken.Tick, Is.EqualTo(0));
        Assert.That(taken.Rows.Length, Is.EqualTo(PlacesModule.Rows));
        for (var row = 0; row < PlacesModule.Rows; row++)
        {
            Assert.That(taken.Rows[row].East, Is.EqualTo((float)PlacesModule.EastOn(tick: 0, row)));
            Assert.That(taken.Rows[row].North, Is.EqualTo((float)PlacesModule.NorthOn(tick: 0, row)));
            Assert.That(taken.Rows[row].People, Is.EqualTo((float)PlacesModule.PeopleOn(tick: 0, row)));
        }
    }
}
