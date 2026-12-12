// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A publication that opted into interpolation hands the reader each row's value from the previous tick
/// beside its current one, and the tick of each (design section 4.2: things that move between ticks opt into
/// interpolation by publishing their previous value too). The sim keeps the previous values, so a reader that
/// skipped ticks still blends across one tick and not across the gap it missed.
/// </summary>
public class PublicationPreviousValuesTests
{
    private const int Buffers = PublicationHandover<PublishedPlace>.MinimumBufferCount;
    private const int Rows = 3;

    private static readonly Fixed64[] First = [Fixed64.Zero, Fixed64.One, Whole(2)];
    private static readonly Fixed64[] Second = [Whole(10), Fixed64.One, Whole(-4)];

    private static readonly float[] FirstDrawn = [0f, 1f, 2f];
    private static readonly float[] SecondDrawn = [10f, 1f, -4f];

    // What Fill leaves on tick 9, which is what a reader that takes tick 10 blends from.
    private static readonly float[] NinthDrawn = [9f, 10f, 11f];

    [Test]
    public void Publish_OfASecondTick_HandsTheReaderBothTicksValuesRowForRow()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows, previousValues: true);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());
        publication.Copy(PublishedPlaceWriter.EastColumn, First);
        publication.Publish(tick: 1);

        publication.Copy(PublishedPlaceWriter.EastColumn, Second);
        publication.Publish(tick: 2);

        Assert.That(handover.TryTake(out var taken), Is.True);
        var current = EastOf(taken.Rows);
        var previous = EastOf(taken.Previous);
        var ticks = (taken.Tick, taken.PreviousTick);
        Assert.Multiple(() =>
        {
            Assert.That(ticks, Is.EqualTo((2L, 1L)));

            // Row 1 did not move and rows 0 and 2 did: each row carries both its values, so a frame between
            // the two ticks blends one row's own old and new value.
            Assert.That(current, Is.EqualTo(SecondDrawn));
            Assert.That(previous, Is.EqualTo(FirstDrawn));
        });
    }

    [Test]
    public void Publish_OfTheFirstTick_HandsTheReaderItsOwnValuesAsThePreviousOnes()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows, previousValues: true);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());

        publication.Copy(PublishedPlaceWriter.EastColumn, First);
        publication.Publish(tick: 7);

        Assert.That(handover.TryTake(out var taken), Is.True);
        var current = EastOf(taken.Rows);
        var previous = EastOf(taken.Previous);
        var ticks = (taken.Tick, taken.PreviousTick);
        Assert.Multiple(() =>
        {
            // Nothing was published before it, so a blend over this publication does not move.
            Assert.That(ticks, Is.EqualTo((7L, 7L)));
            Assert.That(previous, Is.EqualTo(current));
        });
    }

    [Test]
    public void TryTake_OfTickTenAfterTickSeven_GivesTickNinesValuesAsThePreviousOnes()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows, previousValues: true);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());
        for (var tick = 1L; tick <= 7; tick++)
        {
            Fill(publication, tick);
        }

        Assert.That(handover.TryTake(out var seventh), Is.True);
        Assert.That(seventh.Tick, Is.EqualTo(7));
        handover.Release();
        for (var tick = 8L; tick <= 10; tick++)
        {
            Fill(publication, tick);
        }

        Assert.That(handover.TryTake(out var tenth), Is.True);
        var previous = EastOf(tenth.Previous);
        var ticks = (tenth.Tick, tenth.PreviousTick);
        Assert.Multiple(() =>
        {
            // The sim keeps the previous values, so the reader blends across one tick and not across the
            // two it skipped.
            Assert.That(ticks, Is.EqualTo((10L, 9L)));
            Assert.That(previous, Is.EqualTo(NinthDrawn));
        });
    }

    [Test]
    public void Publish_WithoutThePreviousValuesOptIn_HandsOverOnlyTheCurrentRowsBytes()
    {
        var rowBytes = Unsafe.SizeOf<PublishedPlace>();

        var without = HandedOver(previousValues: false);
        var with = HandedOver(previousValues: true);

        Assert.Multiple(() =>
        {
            Assert.That(without.Bytes, Is.EqualTo(Rows * rowBytes), "no previous values were copied");
            Assert.That(without.PreviousTick, Is.EqualTo(PublicationHandover<PublishedPlace>.NothingPublished));
            Assert.That(with.Bytes, Is.EqualTo(2 * Rows * rowBytes));
        });
    }

    // The previous values are copied on the sim thread every tick, so they may not allocate either
    // (performance rule).
    [Test]
    [NonParallelizable]
    public void CopyAndPublish_WithPreviousValuesAfterWarmUp_AllocateNothing()
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows, previousValues: true);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());
        var tick = 0L;

        var allocated = Allocation.Measure(warmUpRuns: 100, measuredRuns: 1_000, _ => Fill(publication, ++tick));

        Assert.That(allocated, Is.Zero);
    }

    private static Fixed64 Whole(long value) => Fixed64.FromRaw(value << 32);

    // What the second column of row r is on a tick: tick + r, so a reader can name the tick a value came
    // from by looking at it.
    private static void Fill(Publication<PublishedPlace> publication, long tick)
    {
        Span<Fixed64> east = stackalloc Fixed64[Rows];
        for (var row = 0; row < Rows; row++)
        {
            east[row] = Whole(tick + row);
        }

        publication.Copy(PublishedPlaceWriter.EastColumn, east);
        publication.Publish(tick);
    }

    private static (long PreviousTick, int Bytes) HandedOver(bool previousValues)
    {
        var handover = new PublicationHandover<PublishedPlace>(Buffers, Rows, previousValues);
        var publication = new Publication<PublishedPlace>(handover, new PublishedPlaceWriter());
        Fill(publication, tick: 1);
        Fill(publication, tick: 2);

        Assert.That(handover.TryTake(out var taken), Is.True);
        return (
            taken.PreviousTick,
            (taken.Rows.Length + taken.Previous.Length) * Unsafe.SizeOf<PublishedPlace>());
    }

    private static float[] EastOf(ReadOnlySpan<PublishedPlace> rows)
    {
        var values = new float[rows.Length];
        for (var row = 0; row < values.Length; row++)
        {
            values[row] = rows[row].East;
        }

        return values;
    }
}
