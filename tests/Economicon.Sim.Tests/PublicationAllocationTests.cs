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

    private static readonly NamespacedId Moving = new("places:moving-view");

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

        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped and nothing waited: both publications were copied on every tick measured,
        // and the reader was taking them the whole time.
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
}
