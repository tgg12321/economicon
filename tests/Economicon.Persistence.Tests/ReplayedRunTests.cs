// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A recorded run played back (design section 6): the world rebuilt from the replay alone, the logged
/// commands handed to it, and every checkpoint hash of the recording compared with the playback's own.
/// </summary>
public class ReplayedRunTests
{
    private const int Ticks = 6;
    private const long TheChangedTick = 2;
    private const long TheTickPlayedTo = 3;
    private const long TheRefusedTick = Ticks - 1;
    private const int ManyRefusedTicks = ReplayedRun.RejectionsKept + 4;

    // Far enough into a run that the ticks before the snapshot outnumber the ones recorded after it.
    private const int TheSnapshotTick = 300;
    private const int TheTickRecordedTo = 600;
    private const int AShortRunsSnapshotTick = 2;
    private const int AShortRunsTickRecordedTo = 4;

    // A run of Ticks ticks hashed its last tick, Ticks - 1, and checkpointed every CheckpointInterval ticks,
    // so no run the replay could be of played a tick past Ticks - 1 + CheckpointInterval. Asking for one
    // more tick than that is asking for a tick the recording says nothing about.
    private const long TheTicksTheRecordingAllows = Ticks - 1 + RecordedRuns.CheckpointInterval + 1;
    private const long MoreTicksThanTheRecordingHolds = TheTicksTheRecordingAllows + 1;

    // All a replay of a run that failed in its first tick holds: tick 0, which the run never hashed.
    private const long TheFailingTickAlone = 1;

    [Test]
    public void PlayToTheEnd_OfTheReplayOfARun_MatchesEveryCheckpointOfTheRecording()
    {
        var replay = RecordedRuns.ReplayOf(Ticks);
        using var host = new SnapshotHost();

        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));
        played.PlayToTheEnd();

        Assert.Multiple(() =>
        {
            Assert.That(played.FirstDifference, Is.Null, "the first checkpoint that differs");
            Assert.That(played.CheckpointsCompared, Is.EqualTo(replay.Checkpoints.Count), "checkpoints compared");
            Assert.That(played.Ticks, Is.EqualTo(Ticks), "the ticks the replay recorded");
            Assert.That(played.World.Tick, Is.EqualTo(Ticks), "the tick the world stands at");
            Assert.That(played.World.StateHashNow(), Is.EqualTo(replay.Checkpoints[^1].Hash), "the final hash");
        });
    }

    [Test]
    public void PlayToTheEnd_OfAReplayWithOneCommandChanged_NamesTheFirstCheckpointThatDiffers()
    {
        var replay = RecordedRuns.ReplayOf(Ticks, changedAt: TheChangedTick);
        using var host = new SnapshotHost();

        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));
        played.PlayToTheEnd();

        Assert.That(played.FirstDifference, Is.Not.Null);
        var difference = played.FirstDifference!.Value;
        Assert.Multiple(() =>
        {
            Assert.That(difference.Tick, Is.EqualTo(TheChangedTick), "the first tick that differs");
            Assert.That(difference.Recorded, Is.EqualTo(replay.Checkpoints[1].Hash), "the recorded hash");
            Assert.That(difference.Played, Is.Not.EqualTo(difference.Recorded), "the hash the playback reached");
            Assert.That(played.World.Tick, Is.EqualTo(TheChangedTick + 1), "a diverged playback stops there");
        });
    }

    [Test]
    public void PlayTo_ATickOfTheReplay_StopsAfterThatTickAndHandsBackTheWorld()
    {
        var replay = RecordedRuns.ReplayOf(Ticks);
        using var host = new SnapshotHost();

        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));
        played.PlayTo(TheTickPlayedTo);

        Assert.Multiple(() =>
        {
            Assert.That(played.World.Tick, Is.EqualTo(TheTickPlayedTo + 1), "the tick the world stands at");
            Assert.That(played.CheckpointsCompared, Is.EqualTo(2), "the checkpoints of ticks 0 and 2");
            Assert.That(played.FirstDifference, Is.Null, "the first checkpoint that differs");
            Assert.That(played.World.StateHashNow(), Is.Not.Zero, "the world the caller reads");
        });
    }

    // What a bisecting comparison does: play both runs to a tick, look, then play on from there.
    [Test]
    public void PlayToTheEnd_AfterPlayingToATick_GoesOnFromThereAndMatchesEveryCheckpoint()
    {
        var replay = RecordedRuns.ReplayOf(Ticks);
        using var host = new SnapshotHost();

        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));
        played.PlayTo(TheTickPlayedTo);
        played.PlayToTheEnd();

        Assert.Multiple(() =>
        {
            Assert.That(played.FirstDifference, Is.Null, "the first checkpoint that differs");
            Assert.That(played.CheckpointsCompared, Is.EqualTo(replay.Checkpoints.Count), "checkpoints compared");
            Assert.That(played.World.Tick, Is.EqualTo(Ticks), "the tick the world stands at");
        });
    }

    // The thread count is the host's, not the replay's: a run recorded on one plays back on another.
    [TestCase(1, 8)]
    [TestCase(8, 1)]
    public void PlayToTheEnd_OnAnotherThreadCountThanTheRecording_MatchesEveryCheckpoint(
        int recordedOn, int playedOn)
    {
        var replay = RecordedRuns.ReplayOf(Ticks, threads: recordedOn);
        using var host = new SnapshotHost(playedOn);

        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));
        played.PlayToTheEnd();

        Assert.Multiple(() =>
        {
            Assert.That(played.FirstDifference, Is.Null, "the first checkpoint that differs");
            Assert.That(played.CheckpointsCompared, Is.EqualTo(replay.Checkpoints.Count), "checkpoints compared");
            Assert.That(played.World.StateHashNow(), Is.EqualTo(replay.Checkpoints[^1].Hash), "the final hash");
        });
    }

    /// <summary>
    /// A run one of whose commands its own validation refused: the playback refuses it again, at the tick
    /// and from the slot the run did and for the reason the action gave, and still matches every
    /// checkpoint. A refusal is part of what a run was, so a tool comparing a run with its playback has the
    /// refusals of both.
    /// </summary>
    [Test]
    public void PlayToTheEnd_OfTheReplayOfARunThatRefusedACommand_RefusesItAgainAtTheSameTick()
    {
        var replay = RecordedRuns.ReplayOf(Ticks, refusedFrom: TheRefusedTick);
        using var host = new SnapshotHost();

        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));
        played.PlayToTheEnd();

        Assert.That(played.Rejected, Is.EqualTo(1), "the commands the playback's world refused");
        var refused = played.Rejections[0];
        Assert.Multiple(() =>
        {
            Assert.That(refused.Tick, Is.EqualTo(TheRefusedTick), "the tick it was refused in");
            Assert.That(refused.Type, Is.EqualTo(TradeModule.PostId), "the command type");
            Assert.That(refused.Reason.ToString(), Is.EqualTo(PostingAction.NoSuchRow), "why it was refused");
            Assert.That(played.FirstDifference, Is.Null, "a refusal the recording holds too is no difference");
        });
    }

    [Test]
    public void PlayToTheEnd_OfAReplayThatRefusesMoreThanAPlaybackKeeps_CountsThemAllAndKeepsTheFirstOnes()
    {
        var replay = RecordedRuns.ReplayOf(ManyRefusedTicks, refusedFrom: 0);
        using var host = new SnapshotHost();

        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));
        played.PlayToTheEnd();

        var kept = played.Rejections.ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(played.Rejected, Is.EqualTo(ManyRefusedTicks), "every tick's command was refused");
            Assert.That(kept, Has.Length.EqualTo(ReplayedRun.RejectionsKept), "the refusals it kept");
            Assert.That(kept[^1].Tick, Is.EqualTo(ReplayedRun.RejectionsKept - 1), "the last one it kept");
            Assert.That(played.FirstDifference, Is.Null, "a refusal the recording holds too is no difference");
        });
    }

    /// <summary>
    /// A replay whose start is a snapshot and not the world's seed: the playback restores the snapshot, so
    /// the world stands at the tick it was taken at and the ticks before it are never replayed, and every
    /// checkpoint the recording took after it still matches - on the thread count that recorded it or another.
    /// </summary>
    [TestCase(1, 8)]
    [TestCase(8, 1)]
    public void PlayToTheEnd_OfAReplayThatStartsFromASnapshot_RestoresItAndMatchesEveryCheckpoint(
        int recordedOn, int playedOn)
    {
        var replay = RecordedRuns.SnapshotStartReplayOf(
            TheSnapshotTick, TheTickRecordedTo, threads: recordedOn);
        using var host = new SnapshotHost(playedOn);

        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));
        played.PlayToTheEnd();

        Assert.That(replay.Snapshot, Is.Not.Null, "the snapshot the replay starts from");
        Assert.Multiple(() =>
        {
            Assert.That(replay.Snapshot!.Tick, Is.EqualTo(TheSnapshotTick), "the tick it was taken at");
            Assert.That(played.FirstDifference, Is.Null, "the first checkpoint that differs");
            Assert.That(played.CheckpointsCompared, Is.EqualTo(replay.Checkpoints.Count), "checkpoints compared");
            Assert.That(played.World.Tick, Is.EqualTo(TheTickRecordedTo), "the tick the world stands at");
            Assert.That(played.World.StateHashNow(), Is.EqualTo(replay.Checkpoints[^1].Hash), "the final hash");
        });
    }

    // A replay with no snapshot section starts from its seed, which is every replay econ run records today.
    [Test]
    public void Of_AReplayThatStartsFromItsSeed_HasNoSnapshotAndRunsFromTickZero()
    {
        var replay = RecordedRuns.ReplayOf(Ticks);
        using var host = new SnapshotHost();

        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));

        Assert.Multiple(() =>
        {
            Assert.That(replay.Snapshot, Is.Null, "the snapshot the replay starts from");
            Assert.That(played.World.Tick, Is.Zero, "the tick the world stands at");
        });
    }

    /// <summary>
    /// A snapshot of a world with a store the replay's own modules do not build: the restore refuses it the
    /// way a saved world is refused, naming the store, before a tick of the playback runs.
    /// </summary>
    [Test]
    public void Of_AReplayWhoseSnapshotHasAStoreTheModulesDoNotBuild_IsRefusedNamingTheStore()
    {
        var replay = RecordedRuns.SnapshotStartReplayOf(
            AShortRunsSnapshotTick, AShortRunsTickRecordedTo, beside: new ExtraStoreModule());
        using var host = new SnapshotHost();

        var refused = Assert.Throws<ByteFormatException>(
            () => ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host)));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.What, Is.EqualTo("World.Stores"), "what the refusal is about");
            Assert.That(refused.Message, Does.Contain(ExtraStoreModule.StockId.ToString()), "the store it names");
        });
    }

    [Test]
    public void PlayTicks_PastTheTicksTheRecordingHolds_RefusesWithoutPlayingATick()
    {
        // The second line of defence behind a failure bundle's head: the head travels beside the replay, so
        // a bundle out of a bug report can ask for ticks the run it carries never played.
        var replay = RecordedRuns.ReplayOf(Ticks);
        using var host = new SnapshotHost();
        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));

        var refused = Assert.Throws<ArgumentOutOfRangeException>(
            () => played.PlayTicks(MoreTicksThanTheRecordingHolds));

        Assert.Multiple(() =>
        {
            Assert.That(
                refused!.Message,
                Does.Contain(
                    (TheTicksTheRecordingAllows - 1).ToString(CultureInfo.InvariantCulture)));
            Assert.That(played.World.Tick, Is.Zero);
        });
    }

    [Test]
    public void PlayTicks_PastTheLastTickTheRecordingHashed_PlaysOnBecauseAFailingTickIsNeverHashed()
    {
        var replay = RecordedRuns.ReplayOf(Ticks);
        using var host = new SnapshotHost();
        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));

        played.PlayTicks(TheTicksTheRecordingAllows);

        Assert.That(played.World.Tick, Is.EqualTo(TheTicksTheRecordingAllows));
    }

    [Test]
    public void PlayTicks_OnAReplayOfARunThatFailedInItsFirstTick_PlaysThatTick()
    {
        // A run whose very first tick failed hashed nothing at all: a checkpoint is written as a tick closes,
        // and that tick never closed. Its bundle still asks for tick 0 to be played, so a replay with no
        // checkpoint is a replay of exactly the tick nobody recorded.
        var replay = RecordedRuns.ReplayOf(ticks: 0);
        using var host = new SnapshotHost();
        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));

        played.PlayTicks(TheFailingTickAlone);

        Assert.Multiple(() =>
        {
            Assert.That(replay.Checkpoints, Is.Empty, "a run that failed in tick 0 hashed nothing");
            Assert.That(played.World.Tick, Is.EqualTo(TheFailingTickAlone), "the tick the world stands at");
        });
    }

    [Test]
    public void PlayTo_ATickTheReplayDoesNotReach_RefusesNamingTheTicksItRecorded()
    {
        var replay = RecordedRuns.ReplayOf(Ticks);
        using var host = new SnapshotHost();
        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));

        var refused = Assert.Throws<ArgumentOutOfRangeException>(() => played.PlayTo(Ticks));

        Assert.That(refused!.Message, Does.Contain(Ticks.ToString(CultureInfo.InvariantCulture)));
    }
}
