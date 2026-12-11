// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A view subscribes and unsubscribes by ID from its own thread while the world advances on the sim's, and
/// the change takes effect at the next <see cref="SystemPhase.Publish"/> (design section 4.2). A publication
/// that opted into interpolation also hands over the columns of the tick before.
/// </summary>
public class WorldSubscriptionTests
{
    private const int Buffers = PublicationHandover<PublishedPlace>.MinimumBufferCount;
    private const int Ticks = 3;
    private const int QuietTicks = 50;

    // Only to fail a hung test instead of blocking the gate: nothing in a subscription makes a side wait.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private static readonly NamespacedId Moving = new("places:moving-view");

    [Test]
    public void Advance_TwiceWithAViewSubscribedToAMovingPublication_HandsItTheTickBeforesColumnsToo()
    {
        using var host = new WorldHost();
        var world = host.Build([new PlacesModule(), ViewingModule.Of("places:moving", Moving, previousValues: true)]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows, previousValues: true);
        world.Subscribe(Moving, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));

        world.Advance();
        world.Advance();

        Assert.That(handover.TryTake(out var taken), Is.True);
        var ticks = (taken.Tick, taken.PreviousTick);
        var east = taken.Rows[1].East;
        var previousEast = taken.Previous[1].East;
        Assert.Multiple(() =>
        {
            Assert.That(ticks, Is.EqualTo((1L, 0L)));
            Assert.That(east, Is.EqualTo((float)PlacesModule.EastOn(tick: 1, row: 1)));
            Assert.That(previousEast, Is.EqualTo((float)PlacesModule.EastOn(tick: 0, row: 1)));
        });
    }

    [Test]
    public void Unsubscribe_BetweenTwoTicks_StopsTheCopyFromTheNextTickOn()
    {
        using var host = new WorldHost();
        var world = host.Build([new PlacesModule()]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        world.Subscribe(PlacesModule.View, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));
        for (var tick = 0; tick < Ticks; tick++)
        {
            world.Advance();
        }

        world.Unsubscribe(PlacesModule.View);
        for (var tick = 0; tick < Ticks; tick++)
        {
            world.Advance();
        }

        Assert.That(world.CopyCountOf(PlacesModule.View), Is.EqualTo(Ticks));
    }

    [Test]
    public void Subscribe_AfterUnsubscribing_HandsTheFirstPublicationItsOwnValuesAsThePreviousOnes()
    {
        using var host = new WorldHost();
        var world = host.Build([new PlacesModule(), ViewingModule.Of("places:moving", Moving, previousValues: true)]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows, previousValues: true);
        var reader = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());
        world.Subscribe(Moving, reader);
        world.Advance();
        world.Advance();
        world.Unsubscribe(Moving);
        world.Advance();

        world.Subscribe(Moving, reader);
        world.Advance();

        Assert.That(handover.TryTake(out var taken), Is.True);
        var ticks = (taken.Tick, taken.PreviousTick);
        var previousEast = taken.Previous[1].East;
        Assert.Multiple(() =>
        {
            // The tick before was not copied, so blending from it would blend across the gap the
            // subscription was away for: the first publication of a subscription stands still instead.
            Assert.That(ticks, Is.EqualTo((3L, 3L)));
            Assert.That(previousEast, Is.EqualTo((float)PlacesModule.EastOn(tick: 3, row: 1)));
        });
    }

    [Test]
    public void Subscribe_WithAReaderThatKeepsNoPreviousValues_FailsNamingTheId()
    {
        using var host = new WorldHost();
        var world = host.Build([new PlacesModule(), ViewingModule.Of("places:moving", Moving, previousValues: true)]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        var reader = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());

        var failure = Assert.Throws<ArgumentException>(() => world.Subscribe(Moving, reader));

        Assert.That(failure!.Message, Does.Contain("'places:moving-view'").And.Contain("tick before"));
    }

    [Test]
    public void SubscribeAndUnsubscribe_FromTheReadersThreadWhileTheWorldAdvances_StartAndStopTheCopy()
    {
        using var host = new WorldHost();
        var world = host.Build([new PlacesModule()]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        var reader = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());
        using var stop = new ManualResetEventSlim(initialState: false);
        var sim = new Thread(() =>
        {
            while (!stop.IsSet)
            {
                world.Advance();
            }
        })
        { IsBackground = true, Name = "sim" };

        sim.Start();
        var startedAt = Advanced(world, past: 0);
        world.Subscribe(PlacesModule.View, reader);
        var subscribed = Took(handover, Ticks, out var lastWhileSubscribed);
        world.Unsubscribe(PlacesModule.View);
        var away = TookWhileTheWorldAdvanced(world, handover, QuietTicks);
        world.Subscribe(PlacesModule.View, reader);
        var again = Took(handover, 1, out var firstAfterResubscribing);
        stop.Set();

        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"subscribed to tick {lastWhileSubscribed}, then asked to stop at tick {away.From}"));
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"away until tick {away.To}, subscribed again at tick {firstAfterResubscribing}"));
        Assert.Multiple(() =>
        {
            Assert.That(startedAt, Is.True, "the world was advancing on the sim thread");
            Assert.That(subscribed, Is.EqualTo(Ticks), "the copy ran while the view was subscribed");
            Assert.That(
                away.To,
                Is.GreaterThan(away.From + QuietTicks),
                "the world advanced over the ticks the view was away for");

            // Whatever the reader still took after the ask was copied before it landed: the copy of the
            // tick that was running may already have happened, and no later tick's did.
            Assert.That(away.Took, Is.LessThanOrEqualTo(1));
            Assert.That(away.Newest, Is.LessThanOrEqualTo(away.From));
            Assert.That(again, Is.EqualTo(1), "the copy ran again once the view subscribed again");
            Assert.That(
                firstAfterResubscribing,
                Is.GreaterThanOrEqualTo(away.To),
                "what it took was copied after it asked, not held over from before");
            Assert.That(handover.SimWaits, Is.Zero);
            Assert.That(handover.ReaderWaits, Is.Zero);
        });

        Assert.That(sim.Join(Patience), Is.True);
    }

    // How many of the next publications the reader took, up to a limit, and the newest tick among them.
    // A reader of its own would not loop; the test does, so that it waits for the sim thread rather than
    // for the hand-over, which never makes it wait.
    private static int Took(PublicationHandover<PublishedPlace> handover, int wanted, out long newest)
    {
        var until = DateTime.UtcNow + Patience;
        var took = 0;
        newest = PublicationHandover<PublishedPlace>.NothingPublished;
        while (took < wanted && DateTime.UtcNow < until)
        {
            if (!handover.TryTake(out var taken))
            {
                continue;
            }

            newest = taken.Tick;
            handover.Release();
            took++;
        }

        return took;
    }

    // How many publications the reader took while the world advanced the next so many ticks and once
    // after them, the newest tick among them, and the ticks the stretch ran from and to. The first tick is
    // read here rather than by the caller, so the reader is certainly taking over the whole stretch however
    // the machine schedules it: between two statements of the caller it could be held off for longer than
    // the stretch itself.
    private static (int Took, long Newest, long From, long To) TookWhileTheWorldAdvanced(
        World world, PublicationHandover<PublishedPlace> handover, long ticks)
    {
        var until = DateTime.UtcNow + Patience;
        var took = 0;
        var newest = PublicationHandover<PublishedPlace>.NothingPublished;

        // The sim thread writes the world's tick and this one reads it, which is all a test needs of it: a
        // read that lags only ends the loop later.
        var from = world.Tick;
        while (world.Tick <= from + ticks && DateTime.UtcNow < until)
        {
            TakeIfHandedOver(handover, ref took, ref newest);
        }

        // Once more after the stretch, which is the drain a reader that was held off for all of it still
        // makes: the hand-over keeps the newest publication until a reader takes it, so one copied before
        // the ask landed would otherwise be the first thing taken after subscribing again.
        TakeIfHandedOver(handover, ref took, ref newest);
        return (took, newest, from, world.Tick);
    }

    private static void TakeIfHandedOver(
        PublicationHandover<PublishedPlace> handover, ref int took, ref long newest)
    {
        if (!handover.TryTake(out var taken))
        {
            return;
        }

        newest = taken.Tick;
        handover.Release();
        took++;
    }

    private static bool Advanced(World world, long past)
    {
        var until = DateTime.UtcNow + Patience;
        while (world.Tick <= past)
        {
            if (DateTime.UtcNow > until)
            {
                return false;
            }
        }

        return true;
    }
}
