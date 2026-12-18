// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What a playback does with a run that reloaded its content mid-flight (work/m3-hot-reload/goal.md, Replay
/// and save boundary). Playing on across a reload is out of scope: the playback has nothing staged, so it
/// runs the ticks before the swap, compares their checkpoints, and refuses at the tick the swap applied at,
/// naming the content on both sides of it. A recording started from a save taken after the reload names the
/// reloaded content in its own head and plays back like any other.
/// </summary>
public class ReplayReloadTests
{
    private const int Ticks = 6;
    private const long ReloadAt = 3;

    // Two checkpoints fall before the reload tick: the interval is 2, so ticks 0 and 2 are hashed and tick 3
    // is where the playback stops.
    private const int CheckpointsBeforeTheReload = 2;

    [Test]
    public void PlayToTheEnd_ARecordingThatReloadedItsContent_RefusesAtTheTickTheReloadApplied()
    {
        var replay = RecordedRuns.ReloadedReplayOf(Ticks, ReloadAt, TheReloadedContent());
        using var host = new SnapshotHost();
        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));

        var refused = Assert.Throws<ReplayStoppedAtAReloadException>(played.PlayToTheEnd);

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Tick, Is.EqualTo(ReloadAt), "the tick the reload applied at");
            Assert.That(played.World.Tick, Is.EqualTo(ReloadAt), "the world stands at it, having not run it");
            Assert.That(played.FirstDifference, Is.Null, "every tick before it reached its recorded hash");
            Assert.That(
                played.CheckpointsCompared,
                Is.EqualTo(CheckpointsBeforeTheReload),
                "the checkpoints of the ticks before it were compared");
        });
    }

    [Test]
    public void PlayToTheEnd_ARecordingThatReloadedItsContent_NamesTheContentOnBothSidesOfTheReload()
    {
        var reloaded = TheReloadedContent();
        var replay = RecordedRuns.ReloadedReplayOf(Ticks, ReloadAt, reloaded);
        using var host = new SnapshotHost();
        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));

        var refused = Assert.Throws<ReplayStoppedAtAReloadException>(played.PlayToTheEnd);

        Assert.Multiple(() =>
        {
            Assert.That(
                refused!.ContentBefore,
                Is.EqualTo(replay.Content.WithItsParts()),
                "the content the run was recorded over");
            Assert.That(
                refused.ContentAfter, Is.EqualTo(reloaded.ToString()), "the content the reload put in use");
            Assert.That(
                refused.Message,
                Does.Contain(refused.ContentBefore).And.Contain(refused.ContentAfter),
                "the message names both, so a report of one says what to load instead");
        });
    }

    /// <summary>
    /// The save boundary: a recording whose start is a save taken after the reload carries the reloaded
    /// content in its head and holds no reload command, so a playback over that content plays every tick and
    /// reaches every hash the run recorded.
    /// </summary>
    [Test]
    public void PlayToTheEnd_ARecordingStartedAfterAReload_PlaysToTheEndOverTheReloadedContent()
    {
        var reloaded = TheReloadedContent();
        var replay = RecordedRuns.SnapshotStartReplayOf(
            from: (int)ReloadAt + 1, to: Ticks, reloadAt: ReloadAt, reloadedTo: reloaded);
        using var host = new SnapshotHost();

        var played = ReplayedRun.Of(
            replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host) with { Content = reloaded });
        played.PlayToTheEnd();

        Assert.Multiple(() =>
        {
            Assert.That(replay.Checkpoints, Is.Not.Empty, "there is something to hold the playback to");
            Assert.That(played.FirstDifference, Is.Null, "the first checkpoint whose hashes differ");
            Assert.That(
                played.CheckpointsCompared, Is.EqualTo(replay.Checkpoints.Count), "all of them compared");
        });
    }

    // The content an edit to the run's packs left: what the recording's reload swapped to, and what no
    // playback of that recording has staged.
    private static ContentFingerprint TheReloadedContent() => ReplayContentTests.OfTheSamplePack();
}
