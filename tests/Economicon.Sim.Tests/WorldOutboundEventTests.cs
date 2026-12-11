// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The event types a module marks outbound, the engine's rejections among them, are handed to the host when
/// the tick closes (design section 4.7): after Advance returns the host reads that tick's events in the order
/// the tick's systems read them, until the next Advance. They are not world state, and the sim never reads
/// them back, so a host that takes them and one that never looks run the same simulation.
/// </summary>
public class WorldOutboundEventTests
{
    private static readonly Signal[] TwoSignals = [new(Row: 1, Amount: 10), new(Row: 2, Amount: 20)];

    /// <summary>
    /// What the host takes at Publish: the tick's events of the type, in publish order. The bug this catches
    /// is a host handed the buffer the next tick publishes into, which would hold the tick's events only
    /// until the next one started.
    /// </summary>
    [Test]
    public void Advance_WithAModulesOutboundEventType_GivesTheHostTheTicksEventsInPublishOrder()
    {
        using var host = new WorldHost();
        var publishing = Publishing(outbound: true);
        var world = host.Build([publishing]);

        world.Advance();

        Assert.That(publishing.Made!.OutboundLastTick.ToArray(), Is.EqualTo(TwoSignals));
    }

    // Good until the next Advance and no longer: a tick that published none hands the host none, rather than
    // the events of the tick before it.
    [Test]
    public void Advance_AfterATickThatPublishedNone_GivesTheHostNoneOfTheTickBeforeIt()
    {
        using var host = new WorldHost();
        var publishing = Publishing(outbound: true, onlyOnTick: 0);
        var world = host.Build([publishing]);

        world.Advance();
        var afterTheTickThatPublished = publishing.Made!.OutboundLastTick.ToArray();
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(afterTheTickThatPublished, Is.EqualTo(TwoSignals));
            Assert.That(publishing.Made!.OutboundLastTick.ToArray(), Is.Empty);
        });
    }

    // A type no module marked outbound is the sim's own: its events live for the tick and reach no host.
    [Test]
    public void Advance_WithAnEventTypeNoModuleMarkedOutbound_GivesTheHostNone()
    {
        using var host = new WorldHost();
        var publishing = Publishing(outbound: false);
        var world = host.Build([publishing]);

        world.Advance();

        Assert.That(publishing.Made!.OutboundLastTick.ToArray(), Is.Empty);
    }

    // The engine's rejection type is outbound: a host learns of every refused command without reading the log.
    [Test]
    public void Advance_WithARejectedCommand_GivesTheHostTheRejection()
    {
        using var host = new WorldHost();
        var rejections = new RejectionsModule([]);
        var world = host.Build([new PostingsModule(), rejections]);
        Commands.Post(world, tick: 0, slot: 2, sequence: 3, row: 0, amount: 0);

        world.Advance();

        Assert.That(rejections.Made!.OutboundLastTick.ToArray(), Is.EqualTo(new[]
        {
            new CommandRejected(
                new NamespacedId(PostingsModule.Post).Key,
                PlayerSlot: 2,
                TargetTick: 0,
                Sequence: 3,
                new NamespacedId(PostingAction.AmountNotPositive).Key),
        }));
    }

    /// <summary>
    /// Outbound events are not world state: the world whose host read every tick's events and the world whose
    /// host never looked leave the same trail, store hash by store hash. The bug this catches is a handing-out
    /// that touches a store, or a sim that reads back what the host did with the events.
    /// </summary>
    [Test]
    public void Advance_WithAHostThatReadsTheOutboundEvents_LeavesTheTrailOfOneThatIgnoresThem()
    {
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var publishing = Publishing(outbound: true);
        var world = host.Build([new PostingsModule(), publishing]);
        var twin = twinHost.Build([new PostingsModule(), Publishing(outbound: true)]);
        Commands.Post(world, tick: 1, slot: 0, sequence: 0, row: 0, amount: 0);
        Commands.Post(twin, tick: 1, slot: 0, sequence: 0, row: 0, amount: 0);

        var read = ReadEveryTick(world, publishing.Made!, ticks: 3);
        Trail.AdvanceTicks(twin, ticks: 3);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.EqualTo(3 * TwoSignals.Length));
            Assert.That(Trail.EntriesOf(world), Is.EqualTo(Trail.EntriesOf(twin)));
        });
    }

    /// <summary>
    /// A tick's outbound events stay where the host can read them while the next tick runs: that tick
    /// publishes into the other buffer, so presentation reads what the sim published and never the events the
    /// sim is publishing right now (the performance rule: the frame never waits on the sim). The bug this
    /// catches is one buffer for both, where the host's events are overwritten under it as the next tick
    /// publishes.
    /// </summary>
    [Test]
    public void OutboundLastTick_WhileTheNextTickPublishes_StillHoldsTheTickBeforeIt()
    {
        using var host = new WorldHost();
        var readMidTick = new List<Signal>();
        var publishing = PublishingTheTicksOwnSignal(readMidTick);
        var world = host.Build([publishing]);

        world.Advance();
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(readMidTick, Is.EqualTo(new[] { new Signal(Row: 0, Amount: 0) }));
            Assert.That(publishing.Made!.OutboundLastTick.ToArray(), Is.EqualTo(new[] { new Signal(1, 1) }));
        });
    }

    /// <summary>
    /// The sim's event queue is empty at the boundary even though the host can still read the tick's outbound
    /// events: the two are not the same buffer, which is what lets a snapshot keep no event
    /// (work/m2-commands-events, item 3).
    /// </summary>
    [Test]
    public void EventQueueIsEmpty_WithTheLastTicksOutboundEventsStillReadable_IsTrue()
    {
        using var host = new WorldHost();
        var publishing = Publishing(outbound: true);
        var world = host.Build([publishing]);

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(world.EventQueueIsEmpty, Is.True);
            Assert.That(publishing.Made!.OutboundLastTick.ToArray(), Is.EqualTo(TwoSignals));
        });
    }

    // A module that publishes two signals a tick, or only on one tick, through the event type it registered.
    private static SignalsModule Publishing(bool outbound, long? onlyOnTick = null) =>
        new(
            "a:publishing",
            posted =>
            [
                new SystemDeclaration(
                    new NamespacedId("a:publisher"),
                    SystemPhase.Update,
                    new ContextSystem((in SystemContext context) =>
                    {
                        if (onlyOnTick is { } tick && context.Tick != tick)
                        {
                            return;
                        }

                        foreach (var signal in TwoSignals)
                        {
                            posted.Publish(in context, signal);
                        }
                    })),
            ],
            outbound: outbound);

    /// <summary>
    /// A module that publishes one signal of the tick's own number, and reads what the host can see while
    /// that tick runs: the only place a test can look at the host's buffer mid-tick.
    /// </summary>
    private static SignalsModule PublishingTheTicksOwnSignal(List<Signal> readMidTick) =>
        new(
            "a:publishing",
            posted =>
            [
                new SystemDeclaration(
                    new NamespacedId("a:publisher"),
                    SystemPhase.Update,
                    new ContextSystem((in SystemContext context) =>
                        posted.Publish(in context, new Signal(context.Tick, context.Tick)))),
                new SystemDeclaration(
                    new NamespacedId("a:looking"),
                    SystemPhase.PostUpdate,
                    new ContextSystem((in SystemContext context) =>
                    {
                        if (context.Tick == 1)
                        {
                            readMidTick.AddRange(posted.OutboundLastTick);
                        }
                    })),
            ],
            outbound: true);

    // The host's own loop: advance, then take what the tick published, as a presentation layer does.
    private static int ReadEveryTick(World world, WorldEvent<Signal> posted, int ticks)
    {
        var read = 0;
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
            read += posted.OutboundLastTick.Length;
        }

        return read;
    }
}
