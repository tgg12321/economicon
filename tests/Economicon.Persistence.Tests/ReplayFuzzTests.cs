// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CsCheck;
using Economicon.Core;
using Economicon.Core.Tests;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A replay off a disk is untrusted input: bytes of no meaning, or a replay with a bit flipped, its end cut
/// off, or bytes added or lost. Whatever the bytes are, reading it either gives the run back or refuses it
/// with <see cref="ByteFormatException"/>: never another exception, and never a hang. Building the playback's
/// run from what was read is held to the same thing, with the refusals <see cref="ReplayedRun.Of"/> documents.
/// </summary>
/// <remarks>
/// A case takes one of the recorded runs <see cref="Replays.Shapes"/> holds, damages it, and reads it to its
/// end under the limits a game would pass. Any exception but <see cref="ByteFormatException"/> comes out of
/// the sample as a failure, and the test returning at all is the proof that no replay hung the reader. The
/// playback cases damage a recording of a real run instead, because only a run this build can play back
/// reaches the world, the snapshot and the command log a playback is built from.
/// </remarks>
public class ReplayFuzzTests
{
    // A few thousand replays inside the gate's second for a fast test.
    private const int FastCases = 2_000;

    // The full size the goal asks for: a hundred thousand replays, in the slow tier.
    private const int SlowCases = 100_000;

    private const int MostRandomBytes = 64;

    // Enough ticks for several commands and checkpoints, and small enough to record in a millisecond.
    private const int TicksRecorded = 4;

    // A playback case builds a world and reads no metric of it, so its sampler keeps the one latest sample.
    private const int TheLatestSampleAlone = 1;

    // Bytes of no meaning hardly ever open as a replay, so they are one case in four and the rest start from
    // a replay a run could have left behind.
    private const int RandomShare = 1;
    private const int ReplayShare = 3;

    /// <summary>
    /// The limits a game that plays these recordings back would pass. The worlds they record hold tens of
    /// entities, so a damaged number larger than this is refused by the reader rather than making room for a
    /// world the recording never had.
    /// </summary>
    private static readonly ReplayReadLimits PlaybackLimits =
        new() { MaxWorldInput = ByteLimits.DefaultCount };

    /// <summary>
    /// The recordings the playback cases damage: a run from tick 0, and one that starts from a snapshot, so
    /// the snapshot section is damaged too.
    /// </summary>
    private static readonly byte[][] Recordings =
    [
        RecordedRuns.BytesOf(TicksRecorded),
        RecordedRuns.SnapshotStartBytesOf(from: TicksRecorded, to: TicksRecorded * 2),
    ];

    [Test]
    public void ReadingARandomOrDamagedReplay_RefusesItAsABadReplayAndNothingElse() =>
        AssertEveryReplayIsReadOrRefusedAsABadReplay(FastCases);

    [Test]
    [Category("Slow")]
    public void ReadingManyRandomOrDamagedReplays_RefusesEachAsABadReplayAndNothingElse() =>
        AssertEveryReplayIsReadOrRefusedAsABadReplay(SlowCases);

    [Test]
    public void PlayingBackADamagedRecording_RefusesItWithAMessageAndNothingElse() =>
        AssertEveryDamagedRecordingIsPlayedBackOrRefusedWithAMessage(FastCases);

    [Test]
    [Category("Slow")]
    public void PlayingBackManyDamagedRecordings_RefusesEachWithAMessageAndNothingElse() =>
        AssertEveryDamagedRecordingIsPlayedBackOrRefusedWithAMessage(SlowCases);

    private static void AssertEveryReplayIsReadOrRefusedAsABadReplay(int cases)
    {
        var refused = 0;
        var read = 0;

        Cases.Sample(
            bytes =>
            {
                try
                {
                    _ = Replays.ReadFrom(bytes);
                    read++;
                }
                catch (ByteFormatException)
                {
                    // The one refusal a replay may raise. Anything else leaves the sample as a failure.
                    refused++;
                }
            },
            iter: cases,
            threads: 1,
            print: static bytes => string.Create(
                CultureInfo.InvariantCulture,
                $"{bytes.Length} bytes: {Convert.ToHexString(bytes)}"));

        Assert.Multiple(() =>
        {
            // Every case is accounted for, so the number the goal asks for is the number really read.
            Assert.That(read + refused, Is.EqualTo(cases));

            // Neither count is vacuous: bytes that read back and bytes that do not both happened.
            Assert.That(refused, Is.GreaterThan(cases / 50));
            Assert.That(read, Is.GreaterThan(cases / 50));
        });
    }

    private static Gen<byte[]> Cases =>
        Gen.Frequency(
            (RandomShare, Gen.Byte.Array[0, MostRandomBytes]),
            (ReplayShare, DamagedReplays));

    private static void AssertEveryDamagedRecordingIsPlayedBackOrRefusedWithAMessage(int cases)
    {
        using var host = new SnapshotHost();
        var refusedReading = 0;
        var refusedBuilding = 0;
        var played = 0;

        void Refused(Exception refusal)
        {
            // A refusal a caller can act on says what was wrong with the file, so an empty one is a failure.
            Assert.That(refusal.Message, Is.Not.Empty);
            refusedBuilding++;
        }

        DamagedRecordings.Sample(
            bytes =>
            {
                Replay replay;
                try
                {
                    replay = Replays.ReadFrom(bytes, PlaybackLimits);
                }
                catch (ByteFormatException)
                {
                    // Damage the reader itself sees, which the reading cases above hold it to.
                    refusedReading++;
                    return;
                }

                // A sampler holds the series of one world, so every case built gets its own, and the
                // scheduler, clock and log the host owns are shared as a game shares them between worlds.
                using var metrics = new MetricSampler(TheLatestSampleAlone);
                try
                {
                    _ = ReplayedRun.Of(
                        replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host) with { Metrics = metrics });
                    played++;
                }
                catch (ByteFormatException refusal)
                {
                    Refused(refusal);
                }
                catch (WorldLoadException refusal)
                {
                    Refused(refusal);
                }
                catch (ReplayRecordedElsewhereException refusal)
                {
                    Refused(refusal);
                }
                catch (InvalidOperationException refusal)
                {
                    // The recording names a module this build has not, which is what a damaged module list
                    // reads as. Anything but these four leaves the sample as a failure.
                    Refused(refusal);
                }
            },
            iter: cases,
            threads: 1,
            print: static bytes => string.Create(
                CultureInfo.InvariantCulture,
                $"{bytes.Length} bytes: {Convert.ToHexString(bytes)}"));

        Assert.Multiple(() =>
        {
            // Every case is accounted for, so the number the goal asks for is the number really played back.
            Assert.That(refusedReading + refusedBuilding + played, Is.EqualTo(cases));

            // No count is vacuous. Damage the reader cannot see is the rarer kind, so it is held to a
            // smaller share: of 2,000 cases, about 1,340 are refused by the reader, 80 while the run is
            // built, and 580 play back (measured 2026-12-12, work/m2-replays/progress.md T12).
            Assert.That(refusedReading, Is.GreaterThan(cases / 50));
            Assert.That(refusedBuilding, Is.GreaterThan(cases / 100));
            Assert.That(played, Is.GreaterThan(cases / 50));
        });
    }

    private static Gen<byte[]> DamagedReplays =>
        Gen.Select(
            Gen.Int[0, Replays.Shapes.Length - 1],
            MessageDamage.Any,
            Gen.Int[0, int.MaxValue],
            Gen.Byte.Array[1, MessageDamage.MostBytesAddedOrLost],
            static (shape, damage, where, with) => damage(Replays.Shapes[shape], where, with));

    private static Gen<byte[]> DamagedRecordings =>
        Gen.Select(
            Gen.Int[0, Recordings.Length - 1],
            MessageDamage.Any,
            Gen.Int[0, int.MaxValue],
            Gen.Byte.Array[1, MessageDamage.MostBytesAddedOrLost],
            static (shape, damage, where, with) => damage(Recordings[shape], where, with));
}
