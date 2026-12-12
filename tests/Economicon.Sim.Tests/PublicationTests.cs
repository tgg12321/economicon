// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The copy that turns a tick's <see cref="Fixed64"/> and <see cref="long"/> columns into the reader's own
/// rows and hands them over (design section 4.2, and section 5 on where floating point is allowed): the sim
/// runs the copy, the reader's own writer does the conversion, and no float is named in
/// <c>Economicon.Sim</c> anywhere along the way.
/// </summary>
public class PublicationTests
{
    private const int Buffers = PublicationHandover<PublishedPlace>.MinimumBufferCount;
    private const int Rows = 3;

    private static readonly Fixed64[] East =
        [Fixed64.Zero, Fixed64.One, Fixed64.FromRaw(-(1L << 32) - 256)];

    private static readonly Fixed64[] North =
        [Fixed64.Epsilon, Fixed64.MaxValue, Fixed64.MinValue];

    private static readonly long[] People = [0, 7, -3];

    [Test]
    public void Publish_AFixed64Column_HandsTheReaderTheValuesInItsOwnNumbers()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());

        publication.Copy(PublishedPlaceWriter.EastColumn, East);
        publication.Publish(tick: 4);

        Assert.That(handover.TryTake(out var taken), Is.True);
        Assert.That(taken.Tick, Is.EqualTo(4));
        Assert.That(EastOf(taken), Is.EqualTo(new[] { 0f, 1f, -1f }));
    }

    [Test]
    public void Publish_ALongColumn_HandsTheReaderTheValuesInItsOwnNumbers()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());

        publication.Copy(PublishedPlaceWriter.PeopleColumn, People);
        publication.Publish(tick: 1);

        Assert.That(handover.TryTake(out var taken), Is.True);
        Assert.That(PeopleOf(taken), Is.EqualTo(new[] { 0f, 7f, -3f }));
    }

    [Test]
    public void Publish_EveryColumnOfARow_FillsEachRowFromAllOfThem()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());

        publication.Copy(PublishedPlaceWriter.EastColumn, East);
        publication.Copy(PublishedPlaceWriter.NorthColumn, North);
        publication.Copy(PublishedPlaceWriter.PeopleColumn, People);
        publication.Publish(tick: 2);

        Assert.That(handover.TryTake(out var taken), Is.True);
        var east = EastOf(taken);
        var north = NorthOf(taken);
        var people = PeopleOf(taken);

        Assert.Multiple(() =>
        {
            Assert.That(east, Is.EqualTo(new[] { 0f, 1f, -1f }));

            // The largest and smallest values, which no float holds to the last place, arrive as the whole
            // numbers either side of the range (tests/Economicon.Core.Tests/Fixed64DisplayTests.cs).
            Assert.That(north, Is.EqualTo(new[] { 1f / 4294967296f, 2147483648f, -2147483648f }));
            Assert.That(people, Is.EqualTo(new[] { 0f, 7f, -3f }));
        });
    }

    [Test]
    public void Publish_OfASecondTick_CopiesEveryColumnAgainIntoTheBufferItNowFills()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());
        publication.Copy(PublishedPlaceWriter.EastColumn, East);
        publication.Publish(tick: 1);

        publication.Copy(PublishedPlaceWriter.EastColumn, North);
        publication.Publish(tick: 2);

        Assert.That(handover.TryTake(out var taken), Is.True);
        Assert.That(taken.Tick, Is.EqualTo(2));
        Assert.That(EastOf(taken), Is.EqualTo(new[] { 1f / 4294967296f, 2147483648f, -2147483648f }));
    }

    [Test]
    public void Copy_ConvertsOnTheThreadThatCopies_AndNeverOnTheReaders()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows);
        var writer = new PublishedPlaceWriter();
        var publication = new Publication<PublishedPlace>(handover, writer);

        publication.Copy(PublishedPlaceWriter.EastColumn, East);
        publication.Publish(tick: 1);
        var columnsTheSimConverted = writer.ColumnsWritten;
        var tookOnAnotherThread = TakenOnAnotherThread(handover);

        Assert.Multiple(() =>
        {
            Assert.That(writer.LastWroteOnThread, Is.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(tookOnAnotherThread, Is.EqualTo(new[] { 0f, 1f, -1f }));

            // Nothing was converted after the hand-over: the reader read numbers of its own form that the
            // sim's thread had already written (goal item 2).
            Assert.That(writer.ColumnsWritten, Is.EqualTo(columnsTheSimConverted));
        });
    }

    [Test]
    public void Publish_WithNoColumnCopiedSinceTheLastOne_HandsOverAPublicationOfNoRows()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());

        publication.Publish(tick: 1);

        Assert.That(handover.TryTake(out var taken), Is.True);

        // A publication of entities whose entities have all been removed has no rows either, so no rows is a
        // publication and not a refusal: the reader is handed the tick and nothing in it, never the rows of
        // an older tick.
        Assert.That((taken.Tick, taken.Rows.Length), Is.EqualTo((1L, 0)));
    }

    [Test]
    public void Publish_WithAColumnOfADifferentLengthFromTheFirst_IsRefusedNamingBothCounts()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());
        publication.Copy(PublishedPlaceWriter.EastColumn, East);
        publication.Copy(PublishedPlaceWriter.PeopleColumn, People.AsSpan(0, 2));

        var refusal = Assert.Throws<InvalidOperationException>(() => publication.Publish(tick: 1));

        Assert.That(refusal!.Message, Does.Contain("2").And.Contain("3"));
    }

    [Test]
    public void Copy_MoreRowsThanTheReadersBuffersHold_IsRefusedNamingTheCapacity()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, rowCapacity: 2);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());

        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => publication.Copy(PublishedPlaceWriter.EastColumn, East));

        Assert.That(refusal!.Message, Does.Contain("2"));
    }

    // Nothing allocates on the sim thread per tick, whatever the copy does (performance rule). The copy
    // runs here on this one thread, which is what Allocation.Measure can count.
    [Test]
    [NonParallelizable]
    public void CopyAndPublish_AfterWarmUp_AllocateNothing()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());
        var tick = 0L;

        var allocated = Allocation.Measure(warmUpRuns: 100, measuredRuns: 1_000, _ =>
        {
            publication.Copy(PublishedPlaceWriter.EastColumn, East);
            publication.Copy(PublishedPlaceWriter.NorthColumn, North);
            publication.Copy(PublishedPlaceWriter.PeopleColumn, People);
            publication.Publish(++tick);
        });

        Assert.That(allocated, Is.Zero);
    }

    private static float[] EastOf(in PublishedRows<PublishedPlace> taken) => Of(taken, row => row.East);

    private static float[] NorthOf(in PublishedRows<PublishedPlace> taken) => Of(taken, row => row.North);

    private static float[] PeopleOf(in PublishedRows<PublishedPlace> taken) => Of(taken, row => row.People);

    private static float[] Of(in PublishedRows<PublishedPlace> taken, Func<PublishedPlace, float> field)
    {
        var values = new float[taken.Rows.Length];
        for (var row = 0; row < values.Length; row++)
        {
            values[row] = field(taken.Rows[row]);
        }

        return values;
    }

    // The reader is another thread by design (design section 4.2), so the take that proves the conversion
    // already happened runs on one.
    private static float[] TakenOnAnotherThread(PublicationHandover<PublishedPlace> handover)
    {
        var taken = Array.Empty<float>();
        var reader = new Thread(() =>
        {
            if (handover.TryTake(out var publication))
            {
                taken = EastOf(publication);
            }

            handover.Release();
        });

        reader.Start();
        reader.Join();

        return taken;
    }
}
