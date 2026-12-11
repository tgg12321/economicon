// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Sim events let the modules of one world react to each other within a tick (design section 4.7): a system
/// publishes through the context it runs in, and the systems after it in the tick's run order read what it
/// published, in the order it was published. Events live one tick and no longer.
/// </summary>
public class WorldEventTests
{
    private const string Publish = "a:publish";
    private const string Read = "a:read";

    [Test]
    public void Advance_WithASystemAfterAPublisher_ReadsWhatThePublisherPublishedInPublishOrder()
    {
        using var host = new WorldHost();
        var seen = new List<Signal>();
        var world = host.Build([Module("a:signals", seen, after: Publish)]);

        world.Advance();

        Assert.That(seen, Is.EqualTo(new[] { new Signal(1, 10), new Signal(2, 20) }));
    }

    [Test]
    public void Advance_WithASystemBeforeAPublisher_ReadsNoneOfThatTicksEventsFromIt()
    {
        using var host = new WorldHost();
        var seen = new List<Signal>();
        var world = host.Build(
        [
            new SignalsModule("a:signals", posted =>
            [
                Signals.Reader(Read, posted, seen),
                Signals.Publisher(Publish, posted, signals: [new Signal(1, 10)], after: Read),
            ]),
        ]);

        world.Advance();
        world.Advance();

        Assert.That(seen, Is.Empty);
    }

    [Test]
    public void Advance_AfterATickWithEvents_StartsTheNextTickWithNoneOfTheEarlierTicks()
    {
        using var host = new WorldHost();
        var seen = new List<Signal>();
        var world = host.Build([Module("a:signals", seen, after: Publish)]);

        world.Advance();
        world.Advance();

        Assert.That(seen, Is.EqualTo(new[]
        {
            new Signal(1, 10), new Signal(2, 20), new Signal(1, 10), new Signal(2, 20),
        }));
    }

    [Test]
    public void EventQueueIsEmpty_AtEveryTickBoundaryOfAWorldThatPublishes_IsTrue()
    {
        using var host = new WorldHost();
        var world = host.Build([Module("a:signals", new List<Signal>(), after: Publish)]);
        var empty = new List<bool> { world.EventQueueIsEmpty };

        for (var tick = 0; tick < 3; tick++)
        {
            world.Advance();
            empty.Add(world.EventQueueIsEmpty);
        }

        Assert.That(empty, Has.Count.EqualTo(4).And.All.True);
    }

    // The read order is the run order of the publishing systems, then what each of them published in turn,
    // and the run order follows from the schedule's constraints and not from the order the modules were
    // handed in.
    [Test]
    public void Advance_WithTwoPublishingModulesHandedInEitherOrder_ReadsTheirEventsInOneOrder()
    {
        using var host = new WorldHost();
        using var reversed = new WorldHost();
        var seen = new List<Signal>();
        var alsoSeen = new List<Signal>();

        TwoPublishers(host, seen).Advance();
        TwoPublishers(reversed, alsoSeen, handedInReverse: true).Advance();

        Assert.That(seen, Is.EqualTo(new[] { new Signal(1, 10), new Signal(2, 20) }));
        Assert.That(alsoSeen, Is.EqualTo(seen));
    }

    // An action's events belong to the engine's command step, which is the first system of every world, so
    // they come before anything a module's system of the same tick published.
    [Test]
    public void Advance_WithAnActionPublishingWhileItApplies_OrdersItsEventsAsTheEnginesCommandStep()
    {
        using var host = new WorldHost();
        var seen = new List<Signal>();
        var world = host.Build(
        [
            new SignalsModule("a:signals", posted =>
            [
                Signals.Publisher(Publish, posted, [new Signal(2, 20)]),
                Signals.Reader(Read, posted, seen, after: Publish),
            ]),
            new SignallingModule(),
        ]);
        Commands.Emit(world, tick: 0, slot: 0, sequence: 0, row: 1, amount: 10);

        world.Advance();

        Assert.That(seen, Is.EqualTo(new[] { new Signal(1, 10), new Signal(2, 20) }));
    }

    [Test]
    public void Advance_WithTicksOfKnownEvents_SamplesHowManyEachTickPublished()
    {
        using var host = new WorldHost();
        var world = host.Build([Module("a:signals", new List<Signal>(), after: Publish)]);

        Trail.AdvanceTicks(world, 3);

        Assert.That(Commands.SamplesOf(host, Signals.PublishedSeries), Is.EqualTo(new long[] { 2, 2, 2 }));
    }

    private static SignalsModule Module(string id, List<Signal> seen, string after) =>
        new(id, posted =>
        [
            Signals.Publisher(Publish, posted, [new Signal(1, 10), new Signal(2, 20)]),
            Signals.Reader(Read, posted, seen, after: after),
        ]);

    // Two modules, one of which registers the type and one of which only names it, each publishing one
    // signal, and a third module that reads them after both.
    private static World TwoPublishers(WorldHost host, List<Signal> seen, bool handedInReverse = false)
    {
        var first = new SignalsModule(
            "a:first", posted => [Signals.Publisher("a:first-publish", posted, [new Signal(1, 10)])]);
        var second = new SignalsModule(
            "a:second",
            posted => [Signals.Publisher("a:second-publish", posted, [new Signal(2, 20)], after: "a:first-publish")],
            registers: false);
        var reader = new SignalsModule(
            "a:reader",
            posted => [Signals.Reader(Read, posted, seen, after: "a:second-publish")],
            registers: false);

        return host.Build(handedInReverse ? [reader, second, first] : [first, second, reader]);
    }
}
