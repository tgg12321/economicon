// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// Why a scrubbed playback stopped short of the tick it was asked for, answered to the caller and never
/// thrown at it (work/m5-replay-scrubber/plan.json, T2): a checkpoint hash the playback did not reach, a
/// recording made on something this build is not, and a recorded content reload a playback cannot follow.
/// </summary>
/// <remarks>
/// The recordings are the short trade-module runs the other playback tests use, which checkpoint every
/// <see cref="RecordedRuns.CheckpointInterval"/> ticks and play in milliseconds, because what is tested here
/// is the answer and not the length of the jump (<see cref="ReplayScrubTests"/> covers that).
/// </remarks>
[TestFixture]
internal sealed class ReplayScrubStopTests
{
    private const int Ticks = 6;

    // The tick whose logged command was recorded with another amount than the world was played with, which
    // is a checkpoint tick: the interval is 2, so ticks 0, 2 and 4 are hashed.
    private const long TheCheckpointThatDiffers = 2;

    // Behind the checkpoint that differs: the tick a jump backward of it lands on, which the recording's
    // own first checkpoint has already been compared at.
    private const long BehindTheDifference = 1;

    private const long TheLastTick = Ticks - 1;

    // The tick a recorded run swapped its content at, which a playback has no candidate staged for.
    private const long TheReloadTick = 3;

    // Nothing here reads a sample; the samplers exist because every world a playback builds registers its
    // metric series into the one it was given, and a sampler takes the series of one world alone.
    private const int SamplesKept = 8;

    // What the sample pack's defs hash to once one of them has been edited: any hash the recording's own is
    // not, since nothing of the edit itself reaches the fingerprint.
    private const ulong ADefEditedHashesTo = 0xFEDC_BA98_7654_3210;

    private readonly List<MetricSampler> _samplers = [];

    [TearDown]
    public void DisposeTheSamplersThePlaybacksRegisteredInto()
    {
        foreach (var sampler in _samplers)
        {
            sampler.Dispose();
        }

        _samplers.Clear();
    }

    [Test]
    public void JumpTo_ARecordingWhoseCheckpointHashDiffers_StopsThereNamingTheTickAndBothHashes()
    {
        var recorded = RecordedRuns.ReplayOf(Ticks, changedAt: TheCheckpointThatDiffers);
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, recorded);

        scrub.JumpTo(TheLastTick);
        scrub.WaitUntilItStands();

        var stop = scrub.Stop;
        Assert.That(stop, Is.Not.Null, "the playback did not reach the tick it was asked for");
        Assert.Multiple(() =>
        {
            Assert.That(stop!.Tick, Is.EqualTo(TheCheckpointThatDiffers), "the checkpoint it stopped at");
            Assert.That(stop.Difference, Is.Not.Null, "which of the three stopped it");
            Assert.That(
                stop.Difference!.Value.Recorded,
                Is.EqualTo(recorded.Checkpoints[1].Hash),
                "the hash the recording holds there");
            Assert.That(
                stop.Difference.Value.Played,
                Is.Not.EqualTo(stop.Difference.Value.Recorded),
                "the hash the playback made there");
            Assert.That(
                stop.Reason,
                Does.Contain("tick 2").And
                    .Contain(Hex(stop.Difference!.Value.Recorded)).And
                    .Contain(Hex(stop.Difference.Value.Played)),
                "the reason a person reads names the tick and both hashes");
            Assert.That(scrub.Failure, Is.Null, "and nothing was thrown at the caller");
        });
    }

    [Test]
    public void JumpTo_ARecordingWhoseCheckpointHashDiffers_PlaysNoTickPastThatCheckpoint()
    {
        var recorded = RecordedRuns.ReplayOf(Ticks, changedAt: TheCheckpointThatDiffers);
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, recorded);

        scrub.JumpTo(TheLastTick);
        scrub.WaitUntilItStands();

        Assert.That(scrub.Tick, Is.EqualTo(TheCheckpointThatDiffers), "the last tick it played");
    }

    [Test]
    public void JumpTo_BehindACheckpointThatDiffers_PlaysAgainFromTheRecordingsFirstTickAndStandsThere()
    {
        var recorded = RecordedRuns.ReplayOf(Ticks, changedAt: TheCheckpointThatDiffers);
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, recorded);
        scrub.JumpTo(TheLastTick);
        scrub.WaitUntilItStands();

        scrub.JumpTo(BehindTheDifference);
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Stop, Is.Null, "the ticks before the difference reach their recorded hashes");
            Assert.That(scrub.Tick, Is.EqualTo(BehindTheDifference), "the tick it stands at");
        });
    }

    [Test]
    public void Open_ARecordingMadeByAnotherEngineVersion_SaysWhatDiffersWithoutThrowingAtTheCaller()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, RecordedRuns.ReplayOf(Ticks));
        scrub.WaitUntilItStands();

        scrub.Open(TheRecordingOfAnotherEngineVersion());
        scrub.WaitUntilItStands();

        var stop = scrub.Stop;
        Assert.That(stop, Is.Not.Null, "the recording was refused");
        Assert.Multiple(() =>
        {
            Assert.That(stop!.Refusal, Is.Not.Null, "which of the three stopped it");
            Assert.That(stop.Refusal!.What, Is.EqualTo("engine version"), "what differs");
            Assert.That(
                stop.Refusal.Here,
                Is.EqualTo(EngineInfo.SimulationVersion.ToString(CultureInfo.InvariantCulture)),
                "what this build is");
            Assert.That(stop.Reason, Is.EqualTo(stop.Refusal.Message), "the engine's own reason");
            Assert.That(scrub.Failure, Is.Null, "and nothing was thrown at the caller");
        });
    }

    /// <summary>
    /// The jump after the refusal goes backward on purpose: that is the one that builds the world again from
    /// the recording the scrub holds, so a scrub left holding the refused recording would be answering with
    /// the refusal a second time instead of playing.
    /// </summary>
    [Test]
    public void Open_ARecordingMadeByAnotherEngineVersion_LeavesThePlaybackStandingInTheRecordingItHad()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, RecordedRuns.ReplayOf(Ticks));
        scrub.JumpTo(TheLastTick);
        scrub.WaitUntilItStands();

        scrub.Open(TheRecordingOfAnotherEngineVersion());
        scrub.WaitUntilItStands();
        var whereItStood = scrub.Tick;
        scrub.JumpTo(BehindTheDifference);
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(whereItStood, Is.EqualTo(TheLastTick), "the refusal moved the playback nowhere");
            Assert.That(scrub.Tick, Is.EqualTo(BehindTheDifference), "and it plays the recording it had");
            Assert.That(scrub.Stop, Is.Null, "reaching every hash that recording holds");
            Assert.That(scrub.Failure, Is.Null, "without faulting the jump");
        });
    }

    [Test]
    public void Open_ARecordingMadeOverOtherContent_SaysTheContentIsTheSideToChange()
    {
        var loaded = ReplayContentTests.OfTheSamplePack();
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, RecordedRuns.ReplayOf(Ticks, content: loaded), loaded);
        scrub.WaitUntilItStands();

        scrub.Open(RecordedRuns.ReplayOf(Ticks, content: TheSamePackWithADefEdited()));
        scrub.WaitUntilItStands();

        var stop = scrub.Stop;
        Assert.That(stop?.Refusal, Is.Not.Null, "the recording was refused on its content");
        Assert.Multiple(() =>
        {
            Assert.That(stop!.Refusal!.OverOtherContent, Is.True, "the packs are the playback's to change");
            Assert.That(stop.Refusal.What, Is.EqualTo(ContentDifference.TheContentHash), "what differs");
            Assert.That(scrub.Failure, Is.Null, "and nothing was thrown at the caller");
        });
    }

    [Test]
    public void JumpTo_PastARecordedContentReload_StopsAtTheTickItAppliedAtWithTheEnginesOwnReason()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, TheRecordingThatReloadedItsContent());

        scrub.JumpTo(TheLastTick);
        scrub.WaitUntilItStands();

        var stop = scrub.Stop;
        Assert.That(stop?.Reload, Is.Not.Null, "the playback stopped at the reload");
        Assert.Multiple(() =>
        {
            Assert.That(stop!.Tick, Is.EqualTo(TheReloadTick), "the tick the swap applied at");
            Assert.That(stop.Reload!.Tick, Is.EqualTo(TheReloadTick));
            Assert.That(stop.Reason, Is.EqualTo(stop.Reload.Message), "the engine's own reason");
            Assert.That(scrub.Tick, Is.EqualTo(TheReloadTick - 1), "the last tick it played");
            Assert.That(scrub.Failure, Is.Null, "and nothing was thrown at the caller");
        });
    }

    [Test]
    public void JumpTo_PastARecordedReloadASecondTime_StopsThereAgainRatherThanPlayingOn()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, TheRecordingThatReloadedItsContent());
        scrub.JumpTo(TheReloadTick);
        scrub.WaitUntilItStands();

        scrub.JumpTo(TheLastTick);
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Stop?.Reload?.Tick, Is.EqualTo(TheReloadTick), "it stops at the reload again");
            Assert.That(scrub.Tick, Is.EqualTo(TheReloadTick - 1), "and played no tick past it");
        });
    }

    [Test]
    public void Open_AnotherRecordingAfterAStop_LeavesNoStopStanding()
    {
        using var host = new SnapshotHost();
        using var scrub = TheScrubOf(host, TheRecordingThatReloadedItsContent());
        scrub.JumpTo(TheLastTick);
        scrub.WaitUntilItStands();

        scrub.Open(RecordedRuns.ReplayOf(Ticks));
        scrub.WaitUntilItStands();

        Assert.Multiple(() =>
        {
            Assert.That(scrub.Stop, Is.Null, "the recording open now has stopped at nothing");
            Assert.That(scrub.Tick, Is.EqualTo(-1), "and stands before its first tick");
        });
    }

    // As a replay's own refusals print a hash, which is how a stop's two hashes are written as well.
    private static string Hex(ulong hash) => "0x" + hash.ToString("X16", CultureInfo.InvariantCulture);

    private static Replay TheRecordingOfAnotherEngineVersion()
    {
        var bytes = RecordedRuns.BytesOf(Ticks);
        Replays.SetSimulationVersion(bytes, EngineInfo.SimulationVersion + 1);
        return Replays.ReadFrom(bytes);
    }

    private static Replay TheRecordingThatReloadedItsContent() =>
        RecordedRuns.ReloadedReplayOf(Ticks, TheReloadTick, ReplayContentTests.OfTheSamplePack());

    // The same packs and modules with a def inside one of them edited: nothing a reader can name, so the
    // refusal is the two hashes and the fact that the content is the side to change.
    private static ContentFingerprint TheSamePackWithADefEdited() =>
        ContentFingerprint.Of([ReplayContentTests.SamplePack], [], [], ADefEditedHashesTo);

    private ReplayScrub TheScrubOf(SnapshotHost host, Replay replay, ContentFingerprint? content = null)
    {
        var scrub = new ReplayScrub(recording => ReplayedRun.Of(
            recording, RecordedRuns.TheTradeModule, TheServicesOf(host, content)));
        scrub.Open(replay);
        return scrub;
    }

    private ReplayWorldHost TheServicesOf(SnapshotHost host, ContentFingerprint? content)
    {
        var metrics = new MetricSampler(SamplesKept);
        _samplers.Add(metrics);
        return RecordedRuns.HostOf(host) with { Metrics = metrics, Content = content };
    }
}
