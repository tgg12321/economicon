// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// Two recordings of the same scenario compared (design section 6): their checkpoint trails bound the
/// interval the runs first part ways in, one re-simulation of each walks that far tick by tick with every
/// store hashed, and the two worlds standing at the first differing tick are diffed to name the field.
/// </summary>
public class RunDivergenceTests
{
    private const int Ticks = 6;

    // Between the checkpoints of ticks 2 and 4, so the trails bound an interval the divergence is inside of
    // and the walk has to look at a tick no recording hashed.
    private const long TheDifferingTick = 3;

    // The checkpoint the trails first disagree at, and the last one they agree at: the interval searched.
    private const long TheDifferingCheckpoint = 4;
    private const long TheLastCheckpointThatAgrees = 2;

    // The runs are played up to and including the tick they part ways at, and no further.
    private const long TheTicksReplayed = TheDifferingTick + 1;

    // The last tick of the run, hashed as the recording's final checkpoint and by no interval checkpoint.
    private const long TheFinalTick = Ticks - 1;

    // A run whose start is a snapshot at this tick checkpoints at ticks 4 and 5 only, so its own first tick
    // is before every entry of its trail.
    private const long TheSnapshotStartTick = 3;

    // A run cut short - by a crash, or by a player who stopped early - hashes its own last tick, so its trail
    // runs out before the longer run's and the two share only the checkpoints up to it.
    private const int TheShorterRun = 4;

    // The shorter run's last tick, which is the last tick both runs hashed and so the far end of the search.
    private const long TheLastTickBothRunsHashed = TheShorterRun - 1;

    private const int AnotherEngineVersion = EngineInfo.SimulationVersion + 1;

    private static readonly StateLimits Limits = StateLimits.Of(defaultPageSize: 20, largestPageSize: 100);

    [Test]
    public void Between_TwoRunsThatPartWaysInsideACheckpointInterval_NamesThatTickAndTheStore()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = RecordedRuns.ReplayOf(Ticks, postedDifferentlyFrom: TheDifferingTick);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var diverged = Bisected(first, second, firstHost, secondHost);

        Assert.Multiple(() =>
        {
            Assert.That(diverged.Tick, Is.EqualTo(TheDifferingTick), "the first differing tick");
            Assert.That(diverged.Stores, Is.EqualTo(new[] { TradeModule.LedgerId }), "the stores that differ");
            Assert.That(diverged.IntervalFrom, Is.EqualTo(TheLastCheckpointThatAgrees + 1), "the interval searched");
            Assert.That(diverged.IntervalTo, Is.EqualTo(TheDifferingCheckpoint), "the interval searched");
            Assert.That(diverged.FirstTicks, Is.EqualTo(TheTicksReplayed), "the ticks the first run replayed");
            Assert.That(diverged.SecondTicks, Is.EqualTo(TheTicksReplayed), "the ticks the second run replayed");
        });
    }

    [Test]
    public void Between_TwoRunsThatPartWays_DiffsBothWorldsAtThatTickAndNamesTheRowAndField()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = RecordedRuns.ReplayOf(Ticks, postedDifferentlyFrom: TheDifferingTick);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var diverged = Bisected(first, second, firstHost, secondHost);

        Assert.That(diverged.Differences.Total, Is.EqualTo(1));
        Assert.That(
            diverged.Differences[0].ToString(),
            Is.EqualTo("a:ledger row 0 field 0: 10 and 110"));
    }

    // Nothing in either trail says anything about a tick before its first entry, so the walk has to start at
    // the run's own first tick and not at a checkpoint.
    [Test]
    public void Between_TwoRunsThatPartWaysBeforeTheirFirstCheckpoint_NamesThatTickAndSearchesFromTheirStart()
    {
        var first = RecordedRuns.SnapshotStartReplayOf(from: (int)TheSnapshotStartTick, to: Ticks);
        var second = RecordedRuns.SnapshotStartReplayOf(
            from: (int)TheSnapshotStartTick, to: Ticks, postedDifferentlyFrom: TheSnapshotStartTick);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var diverged = Bisected(first, second, firstHost, secondHost);

        Assert.Multiple(() =>
        {
            Assert.That(diverged.Tick, Is.EqualTo(TheSnapshotStartTick), "the first differing tick");
            Assert.That(diverged.Stores, Is.EqualTo(new[] { TradeModule.LedgerId }), "the stores that differ");
            Assert.That(diverged.IntervalFrom, Is.EqualTo(TheSnapshotStartTick), "the interval searched");
            Assert.That(diverged.IntervalTo, Is.EqualTo(TheDifferingCheckpoint), "the interval searched");
            Assert.That(diverged.FirstTicks, Is.EqualTo(1), "the ticks the first run replayed");
        });
    }

    // The interval a trail entry stands for ends at its own tick, so a divergence on a checkpoint tick is
    // inside the interval that entry closes and not in the one after it.
    [Test]
    public void Between_TwoRunsThatPartWaysOnACheckpointTick_NamesThatTickAndNotTheOneAfterIt()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = RecordedRuns.ReplayOf(Ticks, postedDifferentlyFrom: TheDifferingCheckpoint);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var diverged = Bisected(first, second, firstHost, secondHost);

        Assert.Multiple(() =>
        {
            Assert.That(diverged.Tick, Is.EqualTo(TheDifferingCheckpoint), "the first differing tick");
            Assert.That(diverged.Stores, Is.EqualTo(new[] { TradeModule.LedgerId }), "the stores that differ");
            Assert.That(diverged.IntervalFrom, Is.EqualTo(TheLastCheckpointThatAgrees + 1), "the interval searched");
            Assert.That(diverged.IntervalTo, Is.EqualTo(TheDifferingCheckpoint), "the interval searched");
            Assert.That(diverged.FirstTicks, Is.EqualTo(TheDifferingCheckpoint + 1), "the ticks the first run replayed");
        });
    }

    // The last tick of a run falls after its last interval checkpoint, and only the recording's final hash
    // covers it: a divergence there is seen in that hash alone.
    [Test]
    public void Between_TwoRunsThatPartWaysAfterTheirLastCheckpoint_NamesThatTickFromTheFinalHash()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = RecordedRuns.ReplayOf(Ticks, postedDifferentlyFrom: TheFinalTick);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var diverged = Bisected(first, second, firstHost, secondHost);

        Assert.Multiple(() =>
        {
            Assert.That(diverged.Tick, Is.EqualTo(TheFinalTick), "the first differing tick");
            Assert.That(diverged.Stores, Is.EqualTo(new[] { TradeModule.LedgerId }), "the stores that differ");
            Assert.That(diverged.IntervalFrom, Is.EqualTo(TheDifferingCheckpoint + 1), "the interval searched");
            Assert.That(diverged.IntervalTo, Is.EqualTo(TheFinalTick), "the interval searched");
            Assert.That(diverged.FirstTicks, Is.EqualTo(TheFinalTick + 1), "the ticks the first run replayed");
        });
    }

    // The one re-simulation of each run is the whole cost of a bisect, so the report counts the playbacks it
    // started: a second pass over either run would show up here and in no other number.
    [Test]
    public void Between_TwoRunsThatPartWays_ReportsOneReSimulationOfEachRun()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = RecordedRuns.ReplayOf(Ticks, postedDifferentlyFrom: TheDifferingTick);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var diverged = Bisected(first, second, firstHost, secondHost);

        Assert.That(diverged.ReSimulations, Is.EqualTo(2));
    }

    // Trails that agree answer the question on their own, so neither run is built or played at all.
    [Test]
    public void Between_TwoRecordingsOfTheSameRun_ReSimulatesNeitherRun()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = RecordedRuns.ReplayOf(Ticks);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var diverged = Bisected(first, second, firstHost, secondHost);

        Assert.That(diverged.ReSimulations, Is.Zero);
    }

    [Test]
    public void Between_TwoRecordingsOfTheSameRun_ReportsNoDivergence()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = RecordedRuns.ReplayOf(Ticks);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var diverged = Bisected(first, second, firstHost, secondHost);

        Assert.Multiple(() =>
        {
            Assert.That(diverged.Tick, Is.Null, "the first differing tick");
            Assert.That(diverged.Stores, Is.Empty, "the stores that differ");
            Assert.That(diverged.Differences.Total, Is.Zero, "the differences at that tick");
            Assert.That(diverged.IntervalFrom, Is.Null, "the interval searched");
            Assert.That(diverged.FirstTicks, Is.Zero, "the ticks the first run replayed");
            Assert.That(diverged.CheckpointsCompared, Is.EqualTo(first.Checkpoints.Count), "the trail entries compared");
        });
    }


    /// <summary>
    /// Two runs of different lengths that part ways past the last checkpoint they share. The trails agree
    /// over every tick both runs hashed a checkpoint at and say nothing after it, so answering from the
    /// trails alone reports two runs that really differ as agreeing: a run cut short is exactly what someone
    /// bisects, and the bug this catches is bisect exiting 0 on it.
    /// </summary>
    [Test]
    public void Between_TwoRunsOfDifferentLengthsThatPartWaysPastTheCheckpointsTheyShare_NamesThatTick()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = RecordedRuns.ReplayOf(TheShorterRun, postedDifferentlyFrom: TheLastTickBothRunsHashed);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var diverged = Bisected(first, second, firstHost, secondHost);

        Assert.Multiple(() =>
        {
            Assert.That(diverged.Tick, Is.EqualTo(TheLastTickBothRunsHashed), "the first differing tick");
            Assert.That(diverged.Stores, Is.EqualTo(new[] { TradeModule.LedgerId }), "the stores that differ");
            Assert.That(
                diverged.IntervalFrom, Is.EqualTo(TheLastCheckpointThatAgrees + 1), "the stretch searched");
            Assert.That(diverged.IntervalTo, Is.EqualTo(TheLastTickBothRunsHashed), "the stretch searched");
            Assert.That(diverged.ReSimulations, Is.EqualTo(2), "one re-simulation of each run");
        });
    }

    /// <summary>
    /// Two runs of different lengths that agree everywhere both of them reached. There is nothing to report
    /// but how far the comparison could go, which is the shorter run's last tick: the bug this catches is a
    /// bisect that answers "they differ" for the ticks only one of the two ran.
    /// </summary>
    [Test]
    public void Between_TwoRunsOfDifferentLengthsThatAgree_ReportsNoDivergenceAndTheTickItSearchedTo()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = RecordedRuns.ReplayOf(TheShorterRun);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var diverged = Bisected(first, second, firstHost, secondHost);

        Assert.Multiple(() =>
        {
            Assert.That(diverged.Tick, Is.Null, "the first differing tick");
            Assert.That(diverged.Stores, Is.Empty, "the stores that differ");
            Assert.That(diverged.IntervalTo, Is.EqualTo(TheLastTickBothRunsHashed), "the stretch searched");
        });
    }

    // Trails taken at different ticks cannot be lined up, and nothing but the trails says where to look.
    [Test]
    public void Between_TwoRunsThatCheckpointedAtDifferentIntervals_IsRefusedNamingBothIntervals()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = Replays.ReadFrom(ADifferentCheckpointInterval(RecordedRuns.BytesOf(Ticks)));
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var refused = Assert.Throws<RunsCannotBeComparedException>(
            () => Bisected(first, second, firstHost, secondHost));

        Assert.That(
            refused!.Message,
            Does.Contain("every 2 ticks").And.Contain("every 3 ticks"));
    }

    // Trails of runs that begin at different ticks share no tick to compare, and the runs would be walked
    // from different states.
    [Test]
    public void Between_TwoRunsThatBeginAtDifferentTicks_IsRefusedNamingBothStarts()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = RecordedRuns.SnapshotStartReplayOf(from: 2, to: Ticks);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var refused = Assert.Throws<RunsCannotBeComparedException>(
            () => Bisected(first, second, firstHost, secondHost));

        Assert.That(refused!.Message, Does.Contain("tick 0").And.Contain("tick 2"));
    }

    // Stores are paired by the order the worlds hold them in, so two runs of different modules cannot be
    // compared store by store at all.
    [Test]
    public void Between_TwoRunsRecordedOfDifferentModules_IsRefusedNamingTheStoreOnlyOneHolds()
    {
        var first = RecordedRuns.ReplayOf(Ticks, postedDifferentlyFrom: TheDifferingTick);
        var second = RecordedRuns.ReplayOf(Ticks, beside: new ExtraStoreModule());
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var refused = Assert.Throws<RunsCannotBeComparedException>(
            () => Bisected(first, second, firstHost, secondHost));

        Assert.That(refused!.Message, Does.Contain("b:stock"));
    }

    // A playback that parts ways with its own recording has no tick of its own left to compare with the
    // other run: what it differs from is itself, which playing it back alone reports.
    [Test]
    public void Between_ARunThatDoesNotPlayItsOwnRecordingBack_IsRefusedNamingThatRun()
    {
        // Logged at a checkpoint tick, so the playback has parted ways with its own recording by the time
        // that tick is compared with the other run's.
        var first = RecordedRuns.ReplayOf(Ticks, changedAt: TheLastCheckpointThatAgrees);
        var second = RecordedRuns.ReplayOf(Ticks, postedDifferentlyFrom: TheDifferingCheckpoint);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var refused = Assert.Throws<RunsCannotBeComparedException>(
            () => Bisected(first, second, firstHost, secondHost));

        Assert.That(
            refused!.Message,
            Does.Contain("the first does not play its own recording back").And.Contain("tick 2"));
    }

    /// <summary>
    /// A system that throws while the runs are re-simulated is an engine error, not a pair of files that
    /// cannot be compared: it comes out as it was thrown, so a caller tells the two apart by its type and
    /// answers an engine error with the exit code it documents for one.
    /// </summary>
    [Test]
    public void Between_ARunWhoseSystemThrowsWhileItIsReSimulated_ThrowsThatAndNotARefusal()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = RecordedRuns.ReplayOf(Ticks, postedDifferentlyFrom: TheDifferingTick);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var threw = Assert.Throws<InvalidOperationException>(
            () => RunDivergence.Between(
                first,
                second,
                _ => new BurningTradeModule(TheDifferingTick),
                RecordedRuns.HostOf(firstHost),
                RecordedRuns.HostOf(secondHost),
                StatePage.Of(Limits, from: 0, limit: null)));

        Assert.Multiple(() =>
        {
            Assert.That(threw, Is.Not.InstanceOf<RunsCannotBeComparedException>());
            Assert.That(threw!.Message, Is.EqualTo(BurningTradeModule.Said));
        });
    }

    /// <summary>
    /// A recording this engine cannot play back at all is the replay reader's own refusal, not a pair of
    /// trails that cannot be lined up: it comes out as the reader threw it, saying both versions, so the
    /// caller tells it apart from a trail that does not line up and from an engine error.
    /// </summary>
    [Test]
    public void Between_ARunRecordedByAnotherEngineVersion_IsRefusedByTheReaderNamingBothVersions()
    {
        var first = RecordedRuns.ReplayOf(Ticks);
        var second = ARecordingOfAnotherEngineVersion();
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(
            () => Bisected(first, second, firstHost, secondHost));

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.Not.InstanceOf<RunsCannotBeComparedException>());
            Assert.That(
                refused!.Message,
                Does.Contain(AnotherEngineVersion.ToString(CultureInfo.InvariantCulture)).And
                    .Contain(EngineInfo.SimulationVersion.ToString(CultureInfo.InvariantCulture)));
        });
    }

    // Recorded with a divergence too, so the trails disagree and the runs are played back at all: a
    // recording whose trail agrees throughout needs no playback and says so without reading further.
    private static Replay ARecordingOfAnotherEngineVersion()
    {
        var bytes = RecordedRuns.BytesOf(Ticks, postedDifferentlyFrom: TheDifferingTick);
        Replays.SetSimulationVersion(bytes, AnotherEngineVersion);
        return Replays.ReadFrom(bytes);
    }

    private static byte[] ADifferentCheckpointInterval(byte[] replay)
    {
        Replays.SetWorldInput(replay, WorldInput.CheckpointInterval, RecordedRuns.CheckpointInterval + 1);
        return replay;
    }

    private static RunDivergence Bisected(
        Replay first, Replay second, SnapshotHost firstHost, SnapshotHost secondHost) =>
        RunDivergence.Between(
            first,
            second,
            RecordedRuns.TheTradeModule,
            RecordedRuns.HostOf(firstHost),
            RecordedRuns.HostOf(secondHost),
            StatePage.Of(Limits, from: 0, limit: null));
}
