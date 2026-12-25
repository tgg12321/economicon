// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;
using SampleScene.Presentation;

namespace Economicon.Session.Tests;

/// <summary>
/// The sample scene run the way the sample's executable runs it: a world of the scene module advanced
/// through a session, with a reader subscribed to the scene's publication. What the reader takes is what the
/// sample's views draw, so these tests say what every figure's place, number and colour is on a given tick,
/// what the tick before it held, and that nothing a reader does reaches the world's hash trail.
/// </summary>
[TestFixture]
internal sealed class SampleScenePublicationTests
{
    // The scene's drift, restated here in the numbers the module documents: a figure crosses its span once
    // every lap, and the spans are as many whole units across as the module's own. A change to either must
    // change these by hand, which is what makes this a test of the published values and not of the formula.
    private const long WholeRaw = 1L << 32;
    private const int LapTicks = 64;
    private const int EastSpanWhole = 8;
    private const int NorthSpanWhole = 4;

    // A narrower box than the scene is built with, and one the scene's own tunable takes: wide enough that
    // every figure still starts somewhere different, narrow enough that none of them stands where it did.
    private const int NarrowEastSpan = 3;

    // The reuse count an entity ID carries the first time its slot is handed out. The scene spawns once and
    // never removes, so every figure keeps the slot it was given, in the order it was spawned.
    private const int FirstUseOfASlot = 1;

    // The tint every figure starts with, which is its own number over the colours the scene is built with.
    private static readonly long[] StartingTints = [0, 1, 2, 3, 0, 1, 2, 3];

    private static NamespacedId RecolourType => SampleSceneModule.Recolour;

    private static NamespacedId SetTunableType { get; } = new(Tunables.CommandType);

    [Test]
    public void SampleScene_AdvancedThroughItsSession_PublishesEveryFigureWithItsPreviousValues()
    {
        using var host = new WorldHost();
        var world = host.Build([new SampleSceneModule()]);
        var handover = Subscribed(world);
        var session = SessionOf(world);

        Plays.Run(session, ticks: 3);

        Assert.That(handover.TryTake(out var taken), Is.True);
        var ticks = (taken.Tick, taken.PreviousTick);
        var figures = FiguresOf(taken.Rows);
        var before = FiguresOf(taken.Previous);
        Assert.Multiple(() =>
        {
            Assert.That(ticks, Is.EqualTo((2L, 1L)));
            Assert.That(figures, Is.EqualTo(FiguresExpectedOn(tick: 2)));
            Assert.That(before, Is.EqualTo(FiguresExpectedOn(tick: 1)));
        });
    }

    [Test]
    public void SampleScene_PublishedOnTheFirstTick_HoldsEveryFigureItWasBuiltWith()
    {
        using var host = new WorldHost();
        var world = host.Build([new SampleSceneModule()]);
        var handover = Subscribed(world);
        var session = SessionOf(world);

        Plays.Run(session, ticks: 1);

        Assert.That(handover.TryTake(out var taken), Is.True);
        var tick = taken.Tick;
        var figures = FiguresOf(taken.Rows);
        Assert.Multiple(() =>
        {
            Assert.That(tick, Is.EqualTo(0L));
            Assert.That(figures, Has.Length.EqualTo(SampleSceneModule.DefaultFigures));
            Assert.That(figures, Is.EqualTo(FiguresExpectedOn(tick: 0)));
        });
    }

    [Test]
    public void SampleScene_RecolouredByACommand_ChangesEveryTintFromTheTickItTargets()
    {
        using var host = new WorldHost();
        var world = host.Build([new SampleSceneModule()]);
        var handover = Subscribed(world);
        var session = SessionOf(world);

        Plays.Run(session, ticks: 1);
        Assert.That(handover.TryTake(out var before), Is.True);
        var tintsBefore = TintsOf(before.Rows);
        handover.Release();
        var target = session.Submit(playerSlot: 0, RecolourType, PayloadOf(new SceneRecolour(Step: 1)));
        Plays.Run(session, ticks: 1);

        Assert.That(handover.TryTake(out var after), Is.True);
        var recolouredAt = after.Tick;
        var tintsAfter = TintsOf(after.Rows);
        var tintsBeforeTheTarget = TintsOf(after.Previous);
        Assert.Multiple(() =>
        {
            Assert.That(tintsBefore, Is.EqualTo(StartingTints));
            Assert.That(recolouredAt, Is.EqualTo(target));
            Assert.That(tintsAfter, Is.EqualTo(new long[] { 1, 2, 3, 0, 1, 2, 3, 0 }));
            Assert.That(tintsBeforeTheTarget, Is.EqualTo(StartingTints));
        });
    }

    [Test]
    public void SampleScene_ItsEastSpanSetByACommand_StandsEveryFigureInTheNarrowerBoxFromThatTick()
    {
        using var host = new WorldHost();
        var world = host.Build([new SampleSceneModule()]);
        var handover = Subscribed(world);
        var session = SessionOf(world);

        Plays.Run(session, ticks: 1);
        Assert.That(handover.TryTake(out _), Is.True);
        handover.Release();
        var target = session.Submit(
            playerSlot: 0,
            SetTunableType,
            PayloadOf(SetTunable.Of(SampleSceneModule.EastSpan, (long)NarrowEastSpan)));
        Plays.Run(session, ticks: 1);

        Assert.That(handover.TryTake(out var after), Is.True);
        var narrowedAt = after.Tick;
        var easts = EastsOf(after.Rows);
        Assert.Multiple(() =>
        {
            Assert.That(narrowedAt, Is.EqualTo(target));
            Assert.That(easts, Is.EqualTo(EastsExpectedOn(narrowedAt, NarrowEastSpan)));
            Assert.That(
                easts,
                Is.Not.EqualTo(EastsExpectedOn(narrowedAt, EastSpanWhole)),
                "the narrower box stands them somewhere the box they were built with does not");
        });
    }

    [Test]
    public void SampleScene_WithAndWithoutASubscriber_HasTheSameHashTrail()
    {
        using var alone = new WorldHost();
        using var watched = new WorldHost();
        var unwatched = alone.Build([new SampleSceneModule()]);
        var seen = watched.Build([new SampleSceneModule()]);
        var handover = Subscribed(seen);

        RecolourAndRun(unwatched, handover: null);
        RecolourAndRun(seen, handover);

        Assert.That(Plays.TrailOf(seen), Is.EqualTo(Plays.TrailOf(unwatched)));
    }

    [Test]
    public void SampleScene_AtOneAndAtEightWorkers_HasTheSameHashTrail()
    {
        using var one = new WorldHost(threads: 1);
        using var eight = new WorldHost(threads: 8);
        var alone = one.Build([new SampleSceneModule()]);
        var spread = eight.Build([new SampleSceneModule()]);

        RecolourAndRun(alone, handover: null);
        RecolourAndRun(spread, handover: null);

        Assert.That(Plays.TrailOf(spread), Is.EqualTo(Plays.TrailOf(alone)));
    }

    // One run of the shape the sample's own executable makes: a recolour scheduled for a later tick, ticks
    // run through the session, and every publication taken when a reader is watching.
    private static void RecolourAndRun(World world, PublicationHandover<PublishedSceneFigure>? handover)
    {
        var session = SessionOf(world);
        Plays.Run(session, ticks: 1);
        session.Submit(playerSlot: 0, RecolourType, PayloadOf(new SceneRecolour(Step: 2)));
        for (var tick = 0; tick < 6; tick++)
        {
            Plays.Run(session, ticks: 1);
            if (handover is not null && handover.TryTake(out _))
            {
                handover.Release();
            }
        }
    }

    private static PlaySession SessionOf(World world) =>
        Plays.Builder(world, Plays.Network().PeerAt(0), commandTypes: [RecolourType, SetTunableType]).Build();

    private static PublicationHandover<PublishedSceneFigure> Subscribed(World world)
    {
        var handover = new PublicationHandover<PublishedSceneFigure>(
            PublicationHandover<PublishedSceneFigure>.MinimumBufferCount,
            SampleSceneModule.DefaultFigures,
            previousValues: true);
        world.Subscribe(
            SampleSceneModule.Figures,
            new Publication<PublishedSceneFigure>(handover, new PublishedSceneWriter()));
        return handover;
    }

    private static byte[] PayloadOf(in SceneRecolour recolour)
    {
        var writer = new ByteWriter(SceneRecolour.ByteCount);
        SceneRecolour.Write(writer, in recolour);
        return writer.Written.ToArray();
    }

    private static byte[] PayloadOf(in SetTunable set)
    {
        var writer = new ByteWriter(SetTunable.ByteCount);
        SetTunable.Write(writer, in set);
        return writer.Written.ToArray();
    }

    // Every published row as one line: the entity it is of, the figure's number, its colour and its place.
    private static string[] FiguresOf(ReadOnlySpan<PublishedSceneFigure> rows)
    {
        var read = new string[rows.Length];
        for (var row = 0; row < rows.Length; row++)
        {
            var figure = rows[row];
            read[row] = string.Create(
                CultureInfo.InvariantCulture,
                $"{figure.Entity} kind {figure.Kind} tint {figure.Tint} at {figure.East}, {figure.North}");
        }

        return read;
    }

    private static float[] EastsOf(ReadOnlySpan<PublishedSceneFigure> rows)
    {
        var read = new float[rows.Length];
        for (var row = 0; row < rows.Length; row++)
        {
            read[row] = rows[row].East;
        }

        return read;
    }

    private static float[] EastsExpectedOn(long tick, int spanWhole)
    {
        var expected = new float[SampleSceneModule.DefaultFigures];
        for (var kind = 0; kind < expected.Length; kind++)
        {
            expected[kind] = PlaceOn(tick, kind, spanWhole);
        }

        return expected;
    }

    private static long[] TintsOf(ReadOnlySpan<PublishedSceneFigure> rows)
    {
        var read = new long[rows.Length];
        for (var row = 0; row < rows.Length; row++)
        {
            read[row] = rows[row].Tint;
        }

        return read;
    }

    private static string[] FiguresExpectedOn(long tick)
    {
        var expected = new string[SampleSceneModule.DefaultFigures];
        for (var kind = 0; kind < expected.Length; kind++)
        {
            expected[kind] = string.Create(
                CultureInfo.InvariantCulture,
                $"{kind}#{FirstUseOfASlot} kind {kind} tint {StartingTints[kind]} at "
                + $"{PlaceOn(tick, kind, EastSpanWhole)}, {PlaceOn(tick, kind, NorthSpanWhole)}");
        }

        return expected;
    }

    private static float PlaceOn(long tick, long kind, int spanWhole)
    {
        var span = spanWhole * WholeRaw;
        var raw = (((kind % spanWhole) * WholeRaw) + (tick % LapTicks * (span / LapTicks))) % span;
        return (float)Fixed64.FromRaw(raw);
    }
}
