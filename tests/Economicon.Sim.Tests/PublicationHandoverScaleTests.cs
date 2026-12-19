// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The hand-over at the size the frame's budget is set on (goal.md, Performance): 100,000 rows of two 8-byte
/// values, the shape of a position and a previous position of each of core-load's entities, and a run of
/// small publications ten times the gate's. It reports the times the hand-over decision record stands on,
/// and the numbers a sequence lock reaches on the same payload, which is the scheme it was chosen over.
/// It asserts counts and order only, never a wall-clock time, so a busy machine cannot make it red
/// (goal.md, Risks: the owner games on this PC while agents work).
/// </summary>
[Category("Slow")]
public class PublicationHandoverScaleTests
{
    private const int Buffers = PublicationHandover<TickedRow>.MinimumBufferCount;
    private const int LoadRows = 100_000;
    private const int LoadPublications = 2_000;
    private const int SmallRows = 8;
    private const int SmallPublications = 1_000_000;
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(2);

    [Test]
    public void Publish_AtPublishLoadsSize_HandsWholePublicationsOverAndNeitherSideWaits()
    {
        var handover = new PublicationHandover<TickedRow>(Buffers, LoadRows);
        var publishTicks = new long[LoadPublications];
        var sim = new Thread(() =>
        {
            for (var tick = 1L; tick <= LoadPublications; tick++)
            {
                var started = Stopwatch.GetTimestamp();
                TickedPublication.Fill(handover, tick, rows: LoadRows);
                publishTicks[tick - 1] = Stopwatch.GetTimestamp() - started;
            }
        })
        { IsBackground = true, Name = "sim" };

        sim.Start();
        var trail = TakenTrail.Take(handover, until: LoadPublications);
        var stopped = sim.Join(Patience);

        Report("hand-over", publishTicks, trail);
        Assert.Multiple(() =>
        {
            Assert.That(stopped, Is.True);
            Assert.That(trail.Torn, Is.Zero, "no take saw rows from more than one publication");
            Assert.That(trail.Backwards, Is.Zero);
            Assert.That(trail.Last, Is.EqualTo(LoadPublications));
            Assert.That(handover.SimWaits, Is.Zero);
            Assert.That(handover.ReaderWaits, Is.Zero);
        });
    }

    [Test]
    public void Handover_OverAMillionPublications_HandsEveryReaderAWholePublicationInTickOrder()
    {
        var handover = new PublicationHandover<TickedRow>(Buffers, SmallRows);
        var sim = new Thread(() =>
        {
            for (var tick = 1L; tick <= SmallPublications; tick++)
            {
                TickedPublication.Fill(handover, tick, rows: SmallRows);
            }
        })
        { IsBackground = true, Name = "sim" };

        sim.Start();
        var trail = TakenTrail.Take(handover, until: SmallPublications);

        Assert.Multiple(() =>
        {
            Assert.That(sim.Join(Patience), Is.True);
            Assert.That(trail.Torn, Is.Zero);
            Assert.That(trail.Backwards, Is.Zero);
            Assert.That(trail.Last, Is.EqualTo(SmallPublications));
            Assert.That(handover.SimWaits, Is.Zero);
            Assert.That(handover.ReaderWaits, Is.Zero);
        });
    }

    // The scheme the decision record rejected, on the same payload: the reader copies the rows out and
    // re-reads the sequence, and a writer that changed them in between leaves it nothing to do but read
    // again. Here it shows what that costs at publish-load's size, and that a reader of a 1.6 MB payload
    // under a writer publishing continuously does retry - which the rules count as a wait.
    [Test]
    public void SequenceLock_AtPublishLoadsSize_MakesItsReaderReadAgain()
    {
        var sequenceLock = new SequenceLock(LoadRows);
        var publishTicks = new long[LoadPublications];
        var writer = new Thread(() =>
        {
            for (var tick = 1L; tick <= LoadPublications; tick++)
            {
                var started = Stopwatch.GetTimestamp();
                sequenceLock.Write(tick);
                publishTicks[tick - 1] = Stopwatch.GetTimestamp() - started;
            }
        })
        { IsBackground = true, Name = "sim" };

        writer.Start();
        var reads = 0;
        var copy = new TickedRow[LoadRows];
        while (sequenceLock.Read(copy) < LoadPublications)
        {
            reads++;
        }

        Assert.That(writer.Join(Patience), Is.True);
        TestContext.Out.WriteLine(
            FormattableString.Invariant($"sequence lock: {Median(publishTicks)} us median write, ")
            + FormattableString.Invariant($"{reads} reads finished while the sim published, ")
            + FormattableString.Invariant($"{sequenceLock.ReadsAgain} reads thrown away and taken again"));
        Assert.That(sequenceLock.ReadsAgain, Is.GreaterThan(0), "a sequence lock's reader retries, which is a wait");
    }

    private static void Report(string scheme, long[] publishTicks, TakenTrail trail)
    {
        var sorted = publishTicks.Order().ToArray();
        TestContext.Out.WriteLine(
            FormattableString.Invariant($"{scheme}: {LoadRows} rows of {Unsafe.SizeOf<TickedRow>()} bytes, ")
            + FormattableString.Invariant($"{LoadPublications} publications, publish ")
            + FormattableString.Invariant($"{Microseconds(sorted[sorted.Length / 2])} us median, ")
            + FormattableString.Invariant($"{Microseconds(sorted[(int)(sorted.Length * 0.99)])} us 99th, ")
            + FormattableString.Invariant($"{Microseconds(sorted[^1])} us max, {trail.Takes} takes"));
    }

    // The retry counter is read after a spin that can run for minutes on a busy PC. A 32-bit counter passed
    // int.MaxValue and came back negative in two recorded full gates, failing the assertion above over a
    // reader that had in fact retried (work/m3-acceptance/progress.md, Adversary round 1).
    [Test]
    public void SequenceLock_CountsTheReadsItThrowsAway_InSixtyFourBits()
    {
        var sequenceLock = new SequenceLock(rows: 1);

        Assert.That(sequenceLock.ReadsAgain, Is.TypeOf<long>());
    }

    private static string Median(long[] publishTicks)
    {
        var sorted = publishTicks.Order().ToArray();
        return Microseconds(sorted[sorted.Length / 2]);
    }

    private static string Microseconds(long timestampTicks) =>
        (timestampTicks * 1_000_000.0 / Stopwatch.Frequency).ToString("F1", CultureInfo.InvariantCulture);

    // A sequence lock over one shared buffer: the writer makes the count odd while it writes, and the reader
    // copies the rows out between two equal even counts or reads them again.
    private sealed class SequenceLock(int rows)
    {
        private readonly TickedRow[] _rows = new TickedRow[rows];
        private int _sequence;

        // Sixty-four bits: the reader spins without a bound, so a long spin on a busy machine passes what a
        // 32-bit counter holds and comes back negative.
        internal long ReadsAgain { get; private set; }

        internal void Write(long tick)
        {
            Volatile.Write(ref _sequence, _sequence + 1);
            for (var row = 0; row < _rows.Length; row++)
            {
                _rows[row] = new TickedRow(tick, (tick * 10) + row);
            }

            Volatile.Write(ref _sequence, _sequence + 1);
        }

        // The tick of the publication it copied out whole.
        internal long Read(TickedRow[] into)
        {
            while (true)
            {
                var before = Volatile.Read(ref _sequence);
                if ((before & 1) == 0)
                {
                    _rows.CopyTo(into, 0);
                    if (Volatile.Read(ref _sequence) == before)
                    {
                        return into[0].Tick;
                    }
                }

                ReadsAgain++;
            }
        }
    }
}
