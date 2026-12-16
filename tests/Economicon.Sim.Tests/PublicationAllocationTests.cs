// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else NUnit runs may run beside this fixture.
[NonParallelizable]
public class PublicationAllocationTests
{
    private const int Buffers = PublicationHandover<PublishedPlace>.MinimumBufferCount;
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 2_000;

    // core-load's own entity shape at a size the fast tier carries, as CoreLoadAllocationTests runs it:
    // 160 entities over four archetypes, 16 removed and 16 spawned a tick in each, so every tick moves the
    // rows the publication's entities are on.
    private const int Entities = 160;
    private const int ChurnPerTick = 16;
    private const int FieldRows = 64;
    private const int ChunkSize = 16;
    private const int EntityTicks = 500;

    private static readonly NamespacedId Moving = new("places:moving-view");
    private static readonly NamespacedId Watched = new("core-load:watched");

    /// <summary>
    /// A byte here is a byte every tick of a world with an open view allocates: the collection the
    /// performance rule forbids on the sim thread, and a hitch in the frame beside it. The buffers, the
    /// subscription and the room for the values of the tick before all belong to the reader's side and are
    /// made before the first tick, so a tick that copies two publications, keeps one's previous values and
    /// hands both to a reader on another thread allocates nothing.
    /// </summary>
    [Test]
    public void Advance_WithPublicationsSubscribedAndAReaderOnAnotherThread_AllocatesNothingOnTheSimThread()
    {
        using var host = new WorldHost(timedTicks: 64);
        var world = host.Build(
            [new PlacesModule(), ViewingModule.Of("places:moving", Moving, previousValues: true)]);
        var still = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        var moving = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows, previousValues: true);
        world.Subscribe(PlacesModule.View, new Publication<PublishedPlace>(still, new PublishedPlaceWriter()));
        world.Subscribe(Moving, new Publication<PublishedPlace>(moving, new PublishedPlaceWriter()));
        using var reader = PublicationReader.Taking(still, moving);

        var firstMeasuredTick = world.Tick + WarmUpTicks;
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.Advance());

        reader.WaitUntilTaken(firstMeasuredTick);

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped and nothing waited: both publications were copied on every tick measured,
        // and the reader took publications from the measured run.
        Assert.Multiple(() =>
        {
            Assert.That(world.CopyCountOf(PlacesModule.View), Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(world.CopyCountOf(Moving), Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(reader.Takes, Is.GreaterThan(0));
            Assert.That(still.SimWaits, Is.Zero);
            Assert.That(still.ReaderWaits, Is.Zero);
            Assert.That(moving.SimWaits, Is.Zero);
            Assert.That(moving.ReaderWaits, Is.Zero);
        });
    }

    /// <summary>
    /// The same on a world of entities that spawn and are removed every tick: the publication works out
    /// where each entity was in the publication before it, which is what a frame blends from, and does it
    /// in the arrays it took when the reader subscribed. A byte a tick here would be a collection during
    /// play (the performance rule).
    /// </summary>
    [Test]
    public void Advance_OfCoreLoadsEntitiesWithAPublicationOfThem_AllocatesNothingOnTheSimThread()
    {
        var module = new CoreLoadModule(Entities, ChurnPerTick, FieldRows);
        var watcher = new ViewingModule(
            "core-load:watcher", Watched, [], [CoreLoadModule.LevelId], previousValues: true)
        {
            Components = [CoreLoadModule.LevelId],
        };
        using var host = new CoreLoadWorld(module, threads: 1, ChunkSize, hashTicks: 8, beside: [watcher]);
        var world = host.Filled();
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Entities, previousValues: true);
        world.Subscribe(Watched, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));
        using var reader = PublicationReader.Taking(handover);

        var firstMeasuredTick = world.Tick + WarmUpTicks;
        var allocated = Allocation.Measure(WarmUpTicks, EntityTicks, _ => world.Advance());

        reader.WaitUntilTaken(firstMeasuredTick);

        Assert.That(allocated, Is.Zero);
        Assert.Multiple(() =>
        {
            // Nothing was skipped and nothing waited, and the world still churns at its size, so every
            // measured tick copied all of its entities while their rows moved under them.
            Assert.That(world.CopyCountOf(Watched), Is.EqualTo(WarmUpTicks + EntityTicks));
            Assert.That(world.Entities.LiveCount, Is.EqualTo(Entities));
            Assert.That(reader.Takes, Is.GreaterThan(0));
            Assert.That(handover.SimWaits, Is.Zero);
            Assert.That(handover.ReaderWaits, Is.Zero);
        });
    }
}
