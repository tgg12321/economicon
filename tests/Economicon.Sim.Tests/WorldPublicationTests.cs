// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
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
    private const int Ticks = 100;

    // More rows than the reader's buffers hold, which is what a copy that does not fit is arranged with.
    private const int TooManyRows = 5;

    // What the refusal of a copy of TooManyRows rows into buffers of PlacesModule.Rows says.
    private const string RealCounts = "of 5 rows does not fit buffers of 3 rows";

    // What the refusal of a copy of the store's rows into buffers one row short says.
    private const string OneRowShort = "of 3 rows does not fit buffers of 2 rows";

    // What the refusal of a publication whose columns cover different rows says.
    private const string UnevenColumns = "every column of one publication covers the same rows";

    // Ordinal ID order puts this before PlacesModule.View and UnevenView, so its copy runs first and it is
    // the publication a failure of theirs could leave handed over on a tick that did not happen.
    private static readonly NamespacedId Other = new("places:other-view");

    private static readonly NamespacedId UnevenView = new("places:uneven-view");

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

    /// <summary>
    /// A tick whose copy threw leaves no publication state behind: the world's contract is that a world
    /// restored to where the failed tick began runs that tick over with its per-tick state empty
    /// (<see cref="World.Advance"/>),
    /// and that holds for the rows a publication's columns had copied when the reader's writer threw
    /// (work/m4-publication/progress.md, T9). The bug it catches: the copy counting those rows twice, so
    /// every later tick fails with a capacity error naming rows no tick ever had.
    /// </summary>
    [Test]
    public void Advance_AfterATickWhoseWriterThrew_StillPublishesTheNextTick()
    {
        using var host = new WorldHost();
        var world = host.Build([new PlacesModule()]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        world.Subscribe(
            PlacesModule.View,
            new Publication<PublishedPlace>(handover, new RefusingPlaceWriter(refusesCall: 1)));
        var beforeTheFailure = SavedWorldState.SnapshotOf(world);

        Assert.Throws<NotSupportedException>(world.Advance);
        world.Restore(beforeTheFailure);
        world.Advance();

        Assert.That(handover.TryTake(out var taken), Is.True);
        Assert.That(taken.Rows.Length, Is.EqualTo(PlacesModule.Rows));

        // The failed tick never closed, so the tick that went through is the same one over again.
        Assert.That(taken.Tick, Is.EqualTo(0));
        for (var row = 0; row < PlacesModule.Rows; row++)
        {
            Assert.That(taken.Rows[row].East, Is.EqualTo((float)PlacesModule.EastOn(tick: 0, row)));
            Assert.That(taken.Rows[row].North, Is.EqualTo((float)PlacesModule.NorthOn(tick: 0, row)));
            Assert.That(taken.Rows[row].People, Is.EqualTo((float)PlacesModule.PeopleOn(tick: 0, row)));
        }
    }

    /// <summary>
    /// The capacity refusal names the rows the publication really has, on the tick after a failed one as on
    /// any other: the counts in it are of this tick's copy and never of what an earlier tick had copied
    /// before it failed (work/m4-publication/progress.md, T9).
    /// </summary>
    [Test]
    public void Advance_AfterATickWhosePublicationDidNotFitTheReader_FailsAgainWithTheRowsItReallyHas()
    {
        using var host = new WorldHost();
        var world = host.Build([new PlacesModule(rowCount: TooManyRows)]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        world.Subscribe(PlacesModule.View, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));
        var beforeTheFailure = SavedWorldState.SnapshotOf(world);

        var first = Assert.Throws<ArgumentOutOfRangeException>(world.Advance);
        world.Restore(beforeTheFailure);
        var second = Assert.Throws<ArgumentOutOfRangeException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(first.Message, Does.Contain(RealCounts));
            Assert.That(second.Message, Does.Contain(RealCounts));
            Assert.That(handover.TryTake(out _), Is.False);
        });
    }

    /// <summary>
    /// A tick's hand-over is all or nothing: when one publication's copy fails, no publication of the tick
    /// reaches any reader, so a restored world runs that tick over (<see cref="World.Advance"/>) with nothing
    /// of the failed one handed over once the world is restored to where that tick began. The bug it
    /// catches: the publication copied before the failing one
    /// was already handed over, and on the retried tick refused the tick's number as one it had published,
    /// naming neither the real cause nor the real publication, on every tick from then on.
    /// </summary>
    [Test]
    public void Advance_AfterATickWhoseSecondPublicationDidNotFitItsReader_FailsWithTheRealCauseUntilItFits()
    {
        using var host = new WorldHost();
        var world = host.Build([new PlacesModule(), ViewingModule.Of("places:other", Other)]);
        var first = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        var tooSmall = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows - 1);
        var second = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        world.Subscribe(Other, new Publication<PublishedPlace>(first, new PublishedPlaceWriter()));
        world.Subscribe(PlacesModule.View, new Publication<PublishedPlace>(tooSmall, new PublishedPlaceWriter()));
        var beforeTheFailure = SavedWorldState.SnapshotOf(world);

        var failed = Assert.Throws<ArgumentOutOfRangeException>(world.Advance);
        var firstWasHandedTheFailedTick = first.TryTake(out _);
        first.Release();
        world.Restore(beforeTheFailure);
        var retried = Assert.Throws<ArgumentOutOfRangeException>(world.Advance);
        world.Restore(beforeTheFailure);
        world.Subscribe(PlacesModule.View, new Publication<PublishedPlace>(second, new PublishedPlaceWriter()));
        world.Advance();

        var firstTook = first.TryTake(out var fromFirst);
        var secondTook = second.TryTake(out var fromSecond);
        var ticks = (fromFirst.Tick, fromSecond.Tick);
        var people = (fromFirst.Rows[1].People, fromSecond.Rows[1].People);
        Assert.Multiple(() =>
        {
            Assert.That(failed.Message, Does.Contain(OneRowShort));
            Assert.That(retried.Message, Does.Contain(OneRowShort));
            Assert.That(firstWasHandedTheFailedTick, Is.False, "nothing of a failed tick reaches a reader");
            Assert.That(firstTook && secondTook, Is.True);
            Assert.That(ticks, Is.EqualTo((0L, 0L)), "the tick that went through is the failed one over again");
            Assert.That(people, Is.EqualTo(((float)PlacesModule.PeopleOn(0, 1), (float)PlacesModule.PeopleOn(0, 1))));
            Assert.That(world.Tick, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// The same when the second publication's reader's writer throws: the tick fails with the writer's own
    /// refusal, and the tick run over hands both publications over as if the failed one never ran.
    /// </summary>
    [Test]
    public void Advance_AfterATickWhoseSecondPublicationsWriterThrew_HandsEveryPublicationTheTickOver()
    {
        using var host = new WorldHost();
        var world = host.Build([new PlacesModule(), ViewingModule.Of("places:other", Other)]);
        var first = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        var second = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        world.Subscribe(Other, new Publication<PublishedPlace>(first, new PublishedPlaceWriter()));
        world.Subscribe(
            PlacesModule.View,
            new Publication<PublishedPlace>(second, new RefusingPlaceWriter(refusesCall: 1)));
        var beforeTheFailure = SavedWorldState.SnapshotOf(world);

        Assert.Throws<NotSupportedException>(world.Advance);
        var firstWasHandedTheFailedTick = first.TryTake(out _);
        first.Release();
        world.Restore(beforeTheFailure);
        world.Advance();
        world.Advance();

        var firstTook = first.TryTake(out var fromFirst);
        var secondTook = second.TryTake(out var fromSecond);
        var ticks = (fromFirst.Tick, fromSecond.Tick);
        var east = (fromFirst.Rows[2].East, fromSecond.Rows[2].East);
        Assert.Multiple(() =>
        {
            Assert.That(firstWasHandedTheFailedTick, Is.False, "nothing of a failed tick reaches a reader");
            Assert.That(firstTook && secondTook, Is.True);
            Assert.That(ticks, Is.EqualTo((1L, 1L)), "both went on to the tick after the one run over");
            Assert.That(east, Is.EqualTo(((float)PlacesModule.EastOn(1, 2), (float)PlacesModule.EastOn(1, 2))));
        });
    }

    /// <summary>
    /// The same when the second publication's columns cover different rows, which is refused once its
    /// columns are copied: that check belongs to the copy, before any publication of the tick is handed
    /// over, or it wedges the world as the two failures above would.
    /// </summary>
    [Test]
    public void Advance_AfterATickWhoseSecondPublicationsColumnsCoverDifferentRows_FailsWithTheRealCause()
    {
        using var host = new WorldHost();
        var uneven = new ViewingModule(
            "places:uneven",
            UnevenView,
            [
                new PublishedColumn(PlacesModule.Towns, PlacesModule.EastColumn),
                new PublishedColumn(FieldsModule.Total, FieldsModule.Column),
            ],
            [PlacesModule.Towns, FieldsModule.Total]);
        var world = host.Build(
            [new PlacesModule(), new FieldsModule(rows: 2), ViewingModule.Of("places:other", Other), uneven]);
        var first = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        world.Subscribe(Other, new Publication<PublishedPlace>(first, new PublishedPlaceWriter()));
        world.Subscribe(
            UnevenView,
            new Publication<PublishedPlace>(
                new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows), new PublishedPlaceWriter()));
        var beforeTheFailure = SavedWorldState.SnapshotOf(world);

        var failed = Assert.Throws<InvalidOperationException>(world.Advance);
        var firstWasHandedTheFailedTick = first.TryTake(out _);
        first.Release();
        world.Restore(beforeTheFailure);
        var retried = Assert.Throws<InvalidOperationException>(world.Advance);
        world.Restore(beforeTheFailure);
        world.Unsubscribe(UnevenView);
        world.Advance();

        var firstTook = first.TryTake(out var fromFirst);
        var tick = fromFirst.Tick;
        Assert.Multiple(() =>
        {
            Assert.That(failed.Message, Does.Contain(UnevenColumns));
            Assert.That(retried.Message, Does.Contain(UnevenColumns));
            Assert.That(firstWasHandedTheFailedTick, Is.False, "nothing of a failed tick reaches a reader");
            Assert.That(firstTook, Is.True);
            Assert.That(tick, Is.Zero, "the tick that went through is the failed one over again");
        });
    }

    [Test]
    public void Publications_OfAWorld_AreTheOnesItsModulesRegistered()
    {
        using var host = new WorldHost();

        var world = host.Build([new PlacesModule(), ViewingModule.Of("places:other", Other)]);

        Assert.That(world.PublicationCount, Is.EqualTo(2));

        // Ordinal ID order, whatever order the modules registered them in.
        Assert.That(world.GetPublication(0), Is.EqualTo(Other));
        Assert.That(world.GetPublication(1), Is.EqualTo(PlacesModule.View));
    }

    [Test]
    public void CopyCountOf_OverAHundredTicks_CountsTheSubscribedPublicationAndNotTheOther()
    {
        using var host = new WorldHost();
        var world = host.Build([new PlacesModule(), ViewingModule.Of("places:other", Other)]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        world.Subscribe(PlacesModule.View, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));

        for (var tick = 0; tick < Ticks; tick++)
        {
            world.Advance();

            // The reader keeps up, so every publication the sim hands over is one it took.
            Assert.That(handover.TryTake(out var taken), Is.True);
            Assert.That(taken.Tick, Is.EqualTo(tick));
            handover.Release();
        }

        Assert.That(world.CopyCountOf(PlacesModule.View), Is.EqualTo(Ticks));
        Assert.That(world.CopyCountOf(Other), Is.Zero);
    }

    [Test]
    public void Subscribe_ToAnIdNoModuleRegistered_FailsNamingTheId()
    {
        using var host = new WorldHost();
        var world = host.Build([new PlacesModule()]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        var reader = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());

        var failure = Assert.Throws<ArgumentException>(() => world.Subscribe(Other, reader));

        Assert.That(failure.Message, Does.Contain("'places:other-view'"));
    }

    [Test]
    public void Build_WithTwoPublicationsUnderOneId_FailsNamingTheIdAndBothModules()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
            [new PlacesModule(), ViewingModule.Of("places:second", PlacesModule.View)]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            failure.Message,
            Does.Contain("'places:view'").And.Contain("'places:mod'").And.Contain("'places:second'"));
    }

    [Test]
    public void Advance_WhenAPublicationCopiesAStoreItDidNotDeclare_FailsNamingThePublicationAndTheStore()
    {
        using var host = new WorldHost();
        var world = host.Build(
            [
                new PlacesModule(),
                new ViewingModule(
                    "places:peeking",
                    Other,
                    [new PublishedColumn(PlacesModule.Towns, PlacesModule.EastColumn)],
                    reads: []),
            ]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        world.Subscribe(Other, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(
            failure.Message,
            Does.Contain("'places:other-view'").And.Contain("'places:towns'").And.Contain("reads"));
    }

    /// <summary>
    /// A publication has no way to write a store: it is handed no store, no system context and no world, so
    /// its own API makes a write impossible (work/m4-publication/progress.md, T3). The world's check on
    /// declared access is the second line, which this shows by smuggling a store into the reader's writer:
    /// the write is refused, naming the publication and the store, and no tick of the world goes through.
    /// </summary>
    [Test]
    public void Advance_WhenAPublicationsWriterWritesAStore_FailsNamingThePublicationAndTheStore()
    {
        using var host = new WorldHost();
        var places = new PlacesModule();
        var world = host.Build([places]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        world.Subscribe(
            PlacesModule.View,
            new Publication<PublishedPlace>(handover, new StoreWritingPlaceWriter(places.Table)));

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(
            failure.Message, Does.Contain("'places:view'").And.Contain("'places:towns'").And.Contain("writes"));

        // The refusal is the end of the tick: nothing of a world a publication tried to write is handed
        // over, and the store the write was refused is unchanged.
        Assert.Multiple(() =>
        {
            Assert.That(handover.TryTake(out _), Is.False);
            Assert.That(world.CopyCountOf(PlacesModule.View), Is.Zero);
        });
    }

    [Test]
    public void Advance_OfTwoWorldsOneModuleBuilt_CopiesOnlyThePublicationOfTheWorldSubscribedTo()
    {
        var module = new PlacesModule();

        // A host apiece: each world records its own series on its own sampler, which is what "two worlds
        // share nothing" means for everything the world is handed.
        using var watching = new WorldHost();
        using var ignoring = new WorldHost();
        var watched = watching.Build([module]);
        var unwatched = ignoring.Build([module]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, PlacesModule.Rows);
        watched.Subscribe(PlacesModule.View, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));

        watched.Advance();
        unwatched.Advance();

        Assert.That(watched.CopyCountOf(PlacesModule.View), Is.EqualTo(1));
        Assert.That(unwatched.CopyCountOf(PlacesModule.View), Is.Zero);
    }

    [Test]
    public void Build_WithAPublicationOfAStoreNoModuleRegistered_FailsNamingThePublicationAndTheStore()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
            [
                new PlacesModule(),
                new ViewingModule(
                    "places:stray", Other, [new PublishedColumn(new NamespacedId("places:nowhere"), 0)], []),
            ]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            failure.Message, Does.Contain("'places:other-view'").And.Contain("'places:nowhere'"));
    }

    [Test]
    public void Build_WithAPublicationOfAColumnTheStoreDoesNotHave_FailsNamingTheColumnAndTheCount()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
            [
                new PlacesModule(),
                new ViewingModule(
                    "places:wide",
                    Other,
                    [new PublishedColumn(PlacesModule.Towns, PlacesModule.PeopleColumn + 1)],
                    [PlacesModule.Towns]),
            ]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            failure.Message,
            Does.Contain("'places:other-view'").And.Contain("column 3").And.Contain("3 columns"));
    }

    [Test]
    public void Build_WithAPublicationThatCopiesNoColumn_FailsNamingThePublication()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new PlacesModule(), new ViewingModule("places:blank", Other, [], [])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'places:other-view'").And.Contain("no column"));
    }
}
