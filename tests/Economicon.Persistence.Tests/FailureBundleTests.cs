// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The bundle a failed run leaves behind (design section 9): the run's replay, the snapshot of the tick
/// before the failure, the last lines of its log with how many there were in all, the hash trail, and the
/// failure the bundle was written for.
/// </summary>
public class FailureBundleTests
{
    private static readonly string[] ThreeLoggedLines =
    [
        """{"tick":0,"message":"opened"}""",
        """{"tick":1,"message":"posted"}""",
        """{"tick":2,"message":"broke"}""",
    ];

    private static readonly ReplayCheckpoint[] TheTrailOfThreeTicks =
    [
        new(0, 0x1111_1111_1111_1111),
        new(1, 0x2222_2222_2222_2222),
        new(2, 0x3333_3333_3333_3333),
    ];

    // How the run checked its rules and how far it got: both travel in the bundle, because a replay records
    // neither, and a playback that checks on other ticks than the run did fails somewhere else or nowhere.
    private const int TheRunsCheckInterval = 7;
    private const int TheTicksTheRunPlayed = 2;

    private static readonly BundledFailure TheBrokenRule = new(
        "invariant", Tick: 2, "a:never-negative", "a:ledger", "a:trade", "row 0 holds -1");

    [Test]
    public void ReadFrom_OfABundleOfAFailedRun_GivesBackEveryPartThatWasPutIn()
    {
        var replay = RecordedRuns.BytesOf(ticks: 4);
        using var host = new SnapshotHost();
        var world = host.Build(new TradeModule());
        world.Advance();
        var bundle = ReadBack(Written(replay, WorldSnapshot.Of(world)));

        Assert.Multiple(() =>
        {
            Assert.That(bundle.Version, Is.EqualTo(FailureBundleWriter.Format));
            Assert.That(bundle.SimulationVersion, Is.EqualTo(EngineInfo.SimulationVersion));
            Assert.That(bundle.RunId, Is.EqualTo("20261214-120000-abcdef"));
            Assert.That(bundle.Scenario, Is.EqualTo("a-failing-scenario"));
            Assert.That(bundle.Failure, Is.EqualTo(TheBrokenRule));
            Assert.That(bundle.Replay.ToArray(), Is.EqualTo(replay));
            Assert.That(bundle.Snapshot, Is.Not.Null);
            Assert.That(bundle.Snapshot!.Tick, Is.EqualTo(1));
            Assert.That(bundle.LogLines, Is.EqualTo(ThreeLoggedLines));
            Assert.That(bundle.LogLineTotal, Is.EqualTo(912));
            Assert.That(bundle.HashTrail, Is.EqualTo(TheTrailOfThreeTicks));
            Assert.That(bundle.Difference, Is.Null);
        });
    }

    [Test]
    public void ReadFrom_OfABundleOfAFailedRun_GivesBackHowTheRunCheckedItsRulesAndHowFarItGot()
    {
        var bundle = ReadBack(Written(RecordedRuns.BytesOf(ticks: 4), snapshot: null));

        Assert.Multiple(() =>
        {
            Assert.That(bundle.CheckInterval, Is.EqualTo(TheRunsCheckInterval));
            Assert.That(bundle.TicksRun, Is.EqualTo(TheTicksTheRunPlayed));
        });
    }

    [Test]
    public void ReadFrom_OfABundleOfAFailureAtTickZero_HoldsTheWorldAsItWasBuilt()
    {
        using var host = new SnapshotHost();
        var world = host.Build(new TradeModule());
        var bundle = ReadBack(Written(RecordedRuns.BytesOf(ticks: 1), WorldSnapshot.Of(world)));

        Assert.That(bundle.Snapshot!.Tick, Is.EqualTo(0));
    }

    [Test]
    public void ReadFrom_OfABundleWhoseRunWasNotReSimulatedAlike_SaysSoWithBothHashes()
    {
        var difference = new ReplayDifference(1, Recorded: 7, Played: 9);
        var bundle = ReadBack(Written(RecordedRuns.BytesOf(ticks: 2), snapshot: null, difference));

        Assert.That(bundle.Difference, Is.EqualTo(difference));
    }

    private static byte[] Written(
        byte[] replay, WorldSnapshot? snapshot, ReplayDifference? difference = null)
    {
        using var into = new MemoryStream();
        using var from = new MemoryStream(replay, writable: false);
        FailureBundleWriter.Write(
            into,
            new FailureBundleContents
            {
                RunId = "20261214-120000-abcdef",
                Scenario = "a-failing-scenario",
                Failure = TheBrokenRule,
                CheckInterval = TheRunsCheckInterval,
                TicksRun = TheTicksTheRunPlayed,
                Replay = from,
                Snapshot = snapshot,
                LogLines = ThreeLoggedLines,
                LogLineTotal = 912,
                HashTrail = TheTrailOfThreeTicks,
                Difference = difference,
            });
        return into.ToArray();
    }

    private static FailureBundle ReadBack(byte[] bytes)
    {
        using var from = new MemoryStream(bytes, writable: false);
        return FailureBundle.ReadFrom(from, new FailureBundleReadLimits());
    }
}
