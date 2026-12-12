// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The world the <c>publish-load</c> scenario measures: every entity carries a place of two fixed-point
/// values, a tick moves it, the churn removes as many entities as it spawns, and the module's own
/// publication hands every place over with the tick before's beside it
/// (work/m4-publication/goal.md, <c>Performance</c>). At the fast tier's size, which is the scenario's
/// shape at a size a gate carries.
/// </summary>
public class PublishLoadTests
{
    private const int Buffers = PublicationHandover<PublishedPlace>.MinimumBufferCount;

    // The scenario's shape at the size the fast tier carries: four archetypes, a churn of one in sixteen.
    private const int Entities = 64;
    private const int ChurnPerTick = 16;

    [Test]
    public void Advance_OfAFilledWorld_PublishesEveryEntitysPlace()
    {
        using var host = new PublishLoadWorld();
        var world = host.Filled();
        var handover = AHandover();
        world.Subscribe(PublishLoadModule.PlacesId, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));

        world.Advance();

        Assert.That(handover.TryTake(out var taken), Is.True);
        Assert.That(taken.Rows.Length, Is.EqualTo(Entities));
        Assert.That(world.Entities.LiveCount, Is.EqualTo(Entities));

        // Every row carries its own entity, and the places are the ones the move left: north is the mirror
        // of east about the spawn, so a row whose two values are unrelated says the copy crossed columns.
        Assert.That(taken.Rows[0].Entity, Is.Not.EqualTo(default(EntityId)));
        Assert.That(taken.Rows[0].East, Is.Not.EqualTo(taken.Rows[0].North));
    }

    [Test]
    public void Advance_OfASecondTick_HandsEveryEntityThePlaceItHadTheTickBefore()
    {
        using var host = new PublishLoadWorld();
        var world = host.Filled();
        var handover = AHandover();
        world.Subscribe(PublishLoadModule.PlacesId, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));
        world.Advance();
        handover.TryTake(out _);
        handover.Release();

        world.Advance();

        Assert.That(handover.TryTake(out var taken), Is.True);
        Assert.That(taken.PreviousTick, Is.EqualTo(taken.Tick - 1));

        // The entity on the first row is one the churn did not remove, so its place moved by one tick's
        // step: the two halves of the hand-over are of two different ticks.
        Assert.That(taken.Previous.Length, Is.EqualTo(taken.Rows.Length));
        Assert.That(taken.Rows[0].East, Is.Not.EqualTo(taken.Previous[0].East));
    }

    [Test]
    public void Advance_OfAHundredTicks_KeepsTheWorldAtTheSizeItChurnsAt()
    {
        using var host = new PublishLoadWorld();
        var world = host.Filled();
        var handover = AHandover();
        world.Subscribe(PublishLoadModule.PlacesId, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));

        for (var tick = 0; tick < 100; tick++)
        {
            world.Advance();
            handover.TryTake(out _);
            handover.Release();
        }

        Assert.That(world.Entities.LiveCount, Is.EqualTo(Entities));
        Assert.That(world.CopyCountOf(PublishLoadModule.PlacesId), Is.EqualTo(100));
    }

    [Test]
    public void Module_OfASizeThatDoesNotSpreadOverItsArchetypes_IsRefused()
    {
        var failure = Assert.Throws<ArgumentException>(
            () => new PublishLoadModule(entities: 65, churnPerTick: 16));

        Assert.That(failure.Message, Does.Contain("65").And.Contain("16"));
    }

    private static PublicationHandover<PublishedPlace> AHandover() =>
        new(Buffers, Entities, previousValues: true);

    // The scenario's world at the fast tier's size, built as the suite builds it.
    private sealed class PublishLoadWorld : IDisposable
    {
        private readonly PublishLoadModule _module = new(Entities, ChurnPerTick);
        private readonly WorldHost _host = new(startingEntityRows: Entities / PublishLoadModule.Archetypes,
            startingEntityCommands: ChurnPerTick * 2);

        internal World Filled()
        {
            var world = _host.Build([_module]);
            for (var fill = 0; fill < _module.FillTicks; fill++)
            {
                world.Advance();
            }

            return world;
        }

        public void Dispose() => _host.Dispose();
    }
}
