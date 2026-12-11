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

    private static readonly NamespacedId Other = new("places:other-view");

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
    /// A tick whose copy threw leaves no publication state behind: the world's contract is that the next
    /// Advance runs the tick over on a world whose per-tick state is empty (<see cref="World.Advance"/>),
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

        Assert.Throws<NotSupportedException>(world.Advance);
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

        var first = Assert.Throws<ArgumentOutOfRangeException>(world.Advance);
        var second = Assert.Throws<ArgumentOutOfRangeException>(world.Advance);

        Assert.Multiple(() =>
        {
            Assert.That(first.Message, Does.Contain(RealCounts));
            Assert.That(second.Message, Does.Contain(RealCounts));
            Assert.That(handover.TryTake(out _), Is.False);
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
