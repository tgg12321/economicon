// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Publishing leaves the world exactly as it was (design section 4.2: the copy only reads; section 4.7:
/// presentation never writes back). Over the same ticks, a world nobody watches, one whose every publication
/// is subscribed and one whose reader holds a buffer for fifty ticks leave the same hash trail, which is
/// what two machines of a lockstep game compare. Whether anyone is watching is a decision of the frame, so
/// it may not be able to change a world's state by a bit.
/// </summary>
public class PublicationHashTrailTests
{
    private const int Buffers = PublicationHandover<PublishedPlace>.MinimumBufferCount;
    private const int Ticks = 100;

    // Long enough that the sim fills every buffer again several times over while the reader holds one.
    private const int HeldTicks = 50;

    // The store PlacesModule registers and the world's own store of its entity IDs: what every tick hashes.
    private const int StoresHashedATick = 2;

    private static readonly NamespacedId Moving = new("places:moving-view");

    [Test]
    public void Advance_WhateverIsSubscribedOrHeld_LeavesTheSameHashTrail()
    {
        using var aloneHost = new WorldHost();
        using var watchedHost = new WorldHost();
        using var holdingHost = new WorldHost();
        var alone = aloneHost.Build(Modules());
        var watched = watchedHost.Build(Modules());
        var holding = holdingHost.Build(Modules());
        var watchedViews = Subscribed(watched);
        var holdingViews = Subscribed(holding);

        AdvanceWithNobodyWatching(alone);
        AdvanceTakingEveryPublication(watched, watchedViews);
        AdvanceHoldingOneBuffer(holding, holdingViews);

        var wanted = Trail.EntriesOf(alone);
        Assert.Multiple(() =>
        {
            Assert.That(Trail.EntriesOf(watched), Is.EqualTo(wanted));
            Assert.That(Trail.EntriesOf(holding), Is.EqualTo(wanted));

            // Nothing was compared empty, and nothing was compared uncopied: every tick hashed the module's
            // store and the world's entity IDs, and the two watched worlds copied both publications on
            // every one of their ticks while the world nobody watched copied neither.
            Assert.That(wanted, Has.Length.EqualTo(Ticks * StoresHashedATick));
            Assert.That(alone.CopyCountOf(PlacesModule.View), Is.Zero);
            Assert.That(alone.CopyCountOf(Moving), Is.Zero);
            Assert.That(watched.CopyCountOf(PlacesModule.View), Is.EqualTo(Ticks));
            Assert.That(watched.CopyCountOf(Moving), Is.EqualTo(Ticks));
            Assert.That(holding.CopyCountOf(PlacesModule.View), Is.EqualTo(Ticks));
            Assert.That(holding.CopyCountOf(Moving), Is.EqualTo(Ticks));
        });
    }

    // Two publications of the one store a system writes every tick: one of this tick's values only, and one
    // that opted into interpolation, so a run with everything subscribed copies both kinds.
    private static IReadOnlyList<IModule> Modules() =>
        [new PlacesModule(), ViewingModule.Of("places:moving", Moving, previousValues: true)];

    private static Views Subscribed(World world)
    {
        var views = new Views(
            new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows),
            new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows, previousValues: true));
        world.Subscribe(
            PlacesModule.View, new Publication<PublishedPlace>(views.Still, new PublishedPlaceWriter()));
        world.Subscribe(Moving, new Publication<PublishedPlace>(views.Moving, new PublishedPlaceWriter()));
        return views;
    }

    private static void AdvanceWithNobodyWatching(World world)
    {
        for (var tick = 0; tick < Ticks; tick++)
        {
            world.Advance();
        }
    }

    private static void AdvanceTakingEveryPublication(World world, Views views)
    {
        for (var tick = 0; tick < Ticks; tick++)
        {
            world.Advance();
            Take(views.Still);
            Take(views.Moving);
        }
    }

    // The case a frame that is drawing one publication while the sim runs on is in: the reader keeps the
    // buffer it took for fifty ticks, and the sim publishes every one of them into the buffers left.
    private static void AdvanceHoldingOneBuffer(World world, Views views)
    {
        world.Advance();
        Assert.That(views.Moving.TryTake(out _), Is.True);
        for (var tick = 1; tick <= HeldTicks; tick++)
        {
            world.Advance();
        }

        views.Moving.Release();
        for (var tick = HeldTicks + 1; tick < Ticks; tick++)
        {
            world.Advance();
        }
    }

    private static void Take(PublicationHandover<PublishedPlace> handover)
    {
        Assert.That(handover.TryTake(out _), Is.True);
        handover.Release();
    }

    // The hand-overs of one world's two publications.
    private sealed record Views(
        PublicationHandover<PublishedPlace> Still, PublicationHandover<PublishedPlace> Moving);
}
