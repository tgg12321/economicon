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
    [Test]
    public void ReadFrom_OfABundleOfAFailedRun_GivesBackEveryPartThatWasPutIn()
    {
        var replay = RecordedRuns.BytesOf(ticks: 4);
        using var host = new SnapshotHost();
        var world = host.Build(new TradeModule());
        world.Advance();
        var bundle = Bundles.ReadBack(Bundles.BytesOf(replay, WorldSnapshot.Of(world)));

        Assert.Multiple(() =>
        {
            Assert.That(bundle.Version, Is.EqualTo(FailureBundleWriter.Format));
            Assert.That(bundle.SimulationVersion, Is.EqualTo(EngineInfo.SimulationVersion));
            Assert.That(bundle.RunId, Is.EqualTo(Bundles.RunId));
            Assert.That(bundle.Scenario, Is.EqualTo(Bundles.Scenario));
            Assert.That(bundle.Failure, Is.EqualTo(Bundles.BrokenRule));
            Assert.That(bundle.Replay.ToArray(), Is.EqualTo(replay));
            Assert.That(bundle.Snapshot, Is.Not.Null);
            Assert.That(bundle.Snapshot!.Tick, Is.EqualTo(1));
            Assert.That(bundle.LogLines, Is.EqualTo(Bundles.LogLines));
            Assert.That(bundle.LogLineTotal, Is.EqualTo(Bundles.LogLineTotal));
            Assert.That(bundle.HashTrail, Is.EqualTo(Bundles.HashTrail));
            Assert.That(bundle.Difference, Is.Null);
        });
    }

    [Test]
    public void ReadFrom_OfABundleOfAFailedRun_GivesBackHowTheRunCheckedItsRulesAndHowFarItGot()
    {
        var bundle = Bundles.ReadBack(Bundles.BytesOf(RecordedRuns.BytesOf(ticks: 4), snapshot: null));

        Assert.Multiple(() =>
        {
            Assert.That(bundle.CheckInterval, Is.EqualTo(Bundles.CheckInterval));
            Assert.That(bundle.TicksRun, Is.EqualTo(Bundles.TicksRun));
        });
    }

    [Test]
    public void ReadFrom_OfABundleOfAFailureAtTickZero_HoldsTheWorldAsItWasBuilt()
    {
        using var host = new SnapshotHost();
        var world = host.Build(new TradeModule());
        var bundle = Bundles.ReadBack(Bundles.BytesOf(RecordedRuns.BytesOf(ticks: 1), WorldSnapshot.Of(world)));

        Assert.That(bundle.Snapshot!.Tick, Is.EqualTo(0));
    }

    [Test]
    public void ReadFrom_OfABundleWhoseRunWasNotReSimulatedAlike_SaysSoWithBothHashes()
    {
        var difference = new ReplayDifference(1, Recorded: 7, Played: 9);
        var bundle = Bundles.ReadBack(Bundles.BytesOf(RecordedRuns.BytesOf(ticks: 2), snapshot: null, difference));

        Assert.That(bundle.Difference, Is.EqualTo(difference));
    }
}
