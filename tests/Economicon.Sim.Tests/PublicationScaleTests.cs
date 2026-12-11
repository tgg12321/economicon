// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The copy at the size the frame's budget is set on (goal.md, Performance): 100,000 rows of two
/// <see cref="Fixed64"/> columns and one count, converted into the reader's own numbers on the sim thread
/// while a reader takes. It reports the times the float boundary's decision record stands on, for the shape
/// chosen - one call per column - and for the shape it was chosen over, one call per row. It asserts counts
/// and order only, never a wall-clock time, so a busy machine cannot make it red (goal.md, Risks).
/// </summary>
[Category("Slow")]
public class PublicationScaleTests
{
    private const int Buffers = PublicationHandover<PublishedPlace>.MinimumBufferCount;
    private const int LoadRows = 100_000;
    private const int LoadPublications = 2_000;

    // Ticks whose copy touches a buffer, or a page of a store, for the first time: the frame's budget is
    // measured after warm-up (goal.md, Performance), so they are reported apart from the rest.
    private const int WarmUpTicks = 100;
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(2);

    private static readonly NamespacedId Moving = new("places:moving-view");

    [Test]
    public void Copy_AtPublishLoadsSize_ConvertsEveryColumnWhileAReaderTakesAndNeitherSideWaits()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, LoadRows);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());
        var columns = LoadColumns.Of(LoadRows);

        var copyTicks = Timed(handover, (tick, _) =>
        {
            publication.Copy(PublishedPlaceWriter.EastColumn, columns.East);
            publication.Copy(PublishedPlaceWriter.NorthColumn, columns.North);
            publication.Copy(PublishedPlaceWriter.PeopleColumn, columns.People);
            publication.Publish(tick);
        });

        Report("one call per column", copyTicks);
        Assert.Multiple(() =>
        {
            Assert.That(handover.SimWaits, Is.Zero);
            Assert.That(handover.ReaderWaits, Is.Zero);
        });
    }

    [Test]
    public void Copy_AtPublishLoadsSizeWithPreviousValues_CostsWhatTheDecisionRecordSaysItDoes()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, LoadRows, previousValues: true);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());
        var columns = LoadColumns.Of(LoadRows);

        var copyTicks = Timed(handover, (tick, _) =>
        {
            publication.Copy(PublishedPlaceWriter.EastColumn, columns.East);
            publication.Copy(PublishedPlaceWriter.NorthColumn, columns.North);
            publication.Copy(PublishedPlaceWriter.PeopleColumn, columns.People);
            publication.Publish(tick);
        });

        Report("one call per column, with previous values", copyTicks);
        Assert.Multiple(() =>
        {
            Assert.That(handover.SimWaits, Is.Zero);
            Assert.That(handover.ReaderWaits, Is.Zero);
        });
    }

    /// <summary>
    /// The same copy over a real table store of a world, which is the number goal item 4 asks for before
    /// entities land: a hundred thousand rows a system writes every tick, published with the values of the
    /// tick before, while a reader takes on another thread. The step's own time is what the world timed it
    /// at, so this is the copy and nothing else of the tick around it.
    /// </summary>
    [Test]
    public void Advance_OfAHundredThousandRowStoreWithPreviousValues_CostsWhatTheDecisionRecordSaysItDoes()
    {
        using var host = new WorldHost(timedTicks: LoadPublications, realClock: true);
        var world = host.Build(
            [new PlacesModule(LoadRows), ViewingModule.Of("places:moving", Moving, previousValues: true)]);
        var handover = new PublicationHandover<PublishedPlace>(Buffers, LoadRows, previousValues: true);
        world.Subscribe(Moving, new Publication<PublishedPlace>(handover, new PublishedPlaceWriter()));
        using var reader = PublicationReader.Taking(handover);

        for (var tick = 0; tick < LoadPublications; tick++)
        {
            world.Advance();
        }

        var copyTicks = CopyTimesOf(world);
        Report("a world's table store, one call per column, with previous values", copyTicks);
        Report("the same after warm-up", copyTicks[WarmUpTicks..]);
        TestContext.Out.WriteLine(
            FormattableString.Invariant(
                $"the first tick's copy took {Microseconds(copyTicks[0])} us, and {reader.Takes} takes ")
            + "finished while the sim copied");
        Assert.Multiple(() =>
        {
            Assert.That(world.CopyCountOf(Moving), Is.EqualTo(LoadPublications));
            Assert.That(world.CopyCountOf(PlacesModule.View), Is.Zero);
            Assert.That(reader.Takes, Is.GreaterThan(0));
            Assert.That(handover.SimWaits, Is.Zero);
            Assert.That(handover.ReaderWaits, Is.Zero);
        });
    }

    [Test]
    public void Copy_AtPublishLoadsSizeOneCallPerRow_CostsWhatTheDecisionRecordSaysItDoes()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, LoadRows);
        var columns = LoadColumns.Of(LoadRows);

        var copyTicks = Timed(handover, (tick, rows) =>
        {
            for (var row = 0; row < LoadRows; row++)
            {
                rows[row] = new PlaceFromValues().From(columns.East[row], columns.North[row], columns.People[row]);
            }

            handover.Publish(tick, LoadRows);
        });

        Report("one call per row", copyTicks);
        Assert.Multiple(() =>
        {
            Assert.That(handover.SimWaits, Is.Zero);
            Assert.That(handover.ReaderWaits, Is.Zero);
        });
    }

    // Publishes LoadPublications times on a thread of its own while a reader takes on another, and gives
    // back how long each publication's copy took.
    private static long[] Timed(
        PublicationHandover<PublishedPlace> handover, Action<long, Span<PublishedPlace>> copy)
    {
        var copyTicks = new long[LoadPublications];
        var sim = new Thread(() =>
        {
            for (var tick = 1L; tick <= LoadPublications; tick++)
            {
                var started = Stopwatch.GetTimestamp();
                copy(tick, handover.RowsToFill());
                copyTicks[tick - 1] = Stopwatch.GetTimestamp() - started;
            }
        })
        { IsBackground = true, Name = "sim" };

        sim.Start();
        var takes = TakeUntil(handover, LoadPublications);

        Assert.That(sim.Join(Patience), Is.True);
        TestContext.Out.WriteLine(FormattableString.Invariant($"{takes} takes finished while the sim copied"));

        return copyTicks;
    }

    // What the world timed its publish step at on each tick it still holds, which is the copy of every
    // subscribed publication and nothing else of the tick (PublishStep runs last in the Publish phase).
    private static long[] CopyTimesOf(World world)
    {
        var step = Array.Find(
            WorldSystemTimes.Of(world),
            system => string.Equals(system.Id, "engine:publish", StringComparison.Ordinal));
        Assert.That(step, Is.Not.Null);
        return step.Timestamps.ToArray();
    }

    private static int TakeUntil(PublicationHandover<PublishedPlace> handover, long last)
    {
        var takes = 0;
        var seen = 0L;
        while (seen < last)
        {
            if (!handover.TryTake(out var publication))
            {
                continue;
            }

            seen = publication.Tick;
            takes++;
            handover.Release();
        }

        return takes;
    }

    private static void Report(string shape, long[] copyTicks)
    {
        var sorted = copyTicks.Order().ToArray();
        TestContext.Out.WriteLine(
            FormattableString.Invariant($"{shape}: {LoadRows} rows of ")
            + FormattableString.Invariant($"{Unsafe.SizeOf<PublishedPlace>()} bytes from two Fixed64 columns ")
            + FormattableString.Invariant($"and one count, {copyTicks.Length} publications, copy ")
            + FormattableString.Invariant($"{Microseconds(sorted[sorted.Length / 2])} us median, ")
            + FormattableString.Invariant($"{Microseconds(sorted[(int)(sorted.Length * 0.99)])} us 99th, ")
            + FormattableString.Invariant($"{Microseconds(sorted[^1])} us max"));
    }

    private static string Microseconds(long timestampTicks) =>
        (timestampTicks * 1_000_000.0 / Stopwatch.Frequency).ToString("F1", CultureInfo.InvariantCulture);

    // The shape the decision record rejected: the reader's code converts one row at a time, through a
    // struct the sim is generic over so the call can be inlined rather than dispatched.
    private interface IPlaceFromValues
    {
        public PublishedPlace From(Fixed64 east, Fixed64 north, long people);
    }

    private readonly struct PlaceFromValues : IPlaceFromValues
    {
        public PublishedPlace From(Fixed64 east, Fixed64 north, long people) =>
            new() { East = (float)east, North = (float)north, People = people };
    }
}
