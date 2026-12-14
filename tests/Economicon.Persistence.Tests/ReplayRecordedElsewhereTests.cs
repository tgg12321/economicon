// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A replay is only valid on the engine version and module list that recorded it (design section 6): one
/// recorded on anything else is refused before a single tick runs, and the refusal names what differs with
/// both values, so a tool can say which side to change.
/// </summary>
public class ReplayRecordedElsewhereTests
{
    private const int Ticks = 6;

    // Some engine version this build is not, whichever one it is.
    private const int AnotherEngineVersion = EngineInfo.SimulationVersion + 1;

    private static readonly ModuleVersion TheRecordedVersion = new(1, 0, 0);
    private static readonly ModuleVersion AnotherModuleVersion = new(2, 0, 0);
    private static readonly NamespacedId AModuleTheReplayDoesNotName = new("a:money");

    [Test]
    public void Of_AReplayRecordedByAnotherEngineVersion_RefusesNamingBothVersions()
    {
        var replay = TheReplayOfAnotherEngineVersion();
        using var host = new SnapshotHost();

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(
            () => ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host)));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Recorded, Is.EqualTo(Text(AnotherEngineVersion)), "what the replay records");
            Assert.That(refused.Here, Is.EqualTo(Text(EngineInfo.SimulationVersion)), "what this build is");
            Assert.That(refused.Message, Does.Contain(Text(AnotherEngineVersion)).And
                .Contain(Text(EngineInfo.SimulationVersion)));
        });
    }

    // Both builds of one commit share the engine version the refusal compares, because it is a constant of
    // the engine itself: nothing of the build it was compiled by reaches it.
    [Test]
    public void Of_AReplayRecordedByAnotherEngineVersion_ComparesTheVersionTheEngineDeclares()
    {
        var replay = TheReplayOfAnotherEngineVersion();
        using var host = new SnapshotHost();

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(
            () => ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host)));

        Assert.That(refused!.Here, Is.EqualTo(Text(EngineInfo.SimulationVersion)));
    }

    // Nothing of the world is built, so no tick can have run: the modules are not even asked for.
    [Test]
    public void Of_AReplayRecordedByAnotherEngineVersion_RefusesBeforeItAsksForAModule()
    {
        var replay = TheReplayOfAnotherEngineVersion();
        using var host = new SnapshotHost();
        var asked = 0;

        Assert.Throws<ReplayRecordedElsewhereException>(() => ReplayedRun.Of(
            replay,
            id =>
            {
                asked++;
                return RecordedRuns.TheTradeModule(id);
            },
            RecordedRuns.HostOf(host)));

        Assert.That(asked, Is.Zero, "the modules the playback asked for");
    }

    [Test]
    public void Of_AReplayNamingAModuleTheCallerHasNot_RefusesNamingTheModuleAndItsRecordedVersion()
    {
        var replay = RecordedRuns.ReplayOf(Ticks);
        using var host = new SnapshotHost();

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(
            () => ReplayedRun.Of(replay, static _ => null, RecordedRuns.HostOf(host)));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Recorded, Does.Contain(RecordedRuns.TradeId.ToString()).And
                .Contain(TheRecordedVersion.ToString()));
            Assert.That(refused.Message, Does.Contain(RecordedRuns.TradeId.ToString()));
        });
    }

    [Test]
    public void Of_AModuleTheCallerHasAtAnotherVersion_RefusesNamingBothVersions()
    {
        var replay = RecordedRuns.ReplayOf(Ticks);
        using var host = new SnapshotHost();

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(() => ReplayedRun.Of(
            replay,
            static _ => new ATradeModuleAtAnotherVersion(),
            RecordedRuns.HostOf(host)));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Recorded, Does.Contain(TheRecordedVersion.ToString()), "the recorded version");
            Assert.That(refused.Here, Does.Contain(AnotherModuleVersion.ToString()), "the version here");
            Assert.That(refused.Message, Does.Contain(RecordedRuns.TradeId.ToString()), "the module");
        });
    }

    [Test]
    public void Of_APlaybackMissingAModuleTheReplayNames_RefusesNamingTheModule()
    {
        var replay = RecordedRuns.ReplayOf(Ticks);
        using var host = new SnapshotHost();

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(() => ReplayedRun.Of(
            replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host), playing: []));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Recorded, Does.Contain(RecordedRuns.TradeId.ToString()), "what it records");
            Assert.That(refused.Here, Does.Contain("no"), "that the playback has no such module");
        });
    }

    [Test]
    public void Of_APlaybackWithAModuleTheReplayDoesNotName_RefusesNamingTheExtraModule()
    {
        var replay = RecordedRuns.ReplayOf(Ticks);
        using var host = new SnapshotHost();
        ReplayModule[] playing =
        [
            new(RecordedRuns.TradeId, TheRecordedVersion),
            new(AModuleTheReplayDoesNotName, TheRecordedVersion),
        ];

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(() => ReplayedRun.Of(
            replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host), playing));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Here, Does.Contain(AModuleTheReplayDoesNotName.ToString()), "the extra module");
            Assert.That(refused.Recorded, Does.Contain("no"), "that the replay records no such module");
        });
    }

    [Test]
    public void Of_APlaybackOnTheModulesTheReplayNames_PlaysBackEveryCheckpoint()
    {
        var replay = RecordedRuns.ReplayOf(Ticks);
        using var host = new SnapshotHost();
        ReplayModule[] playing = [new(RecordedRuns.TradeId, TheRecordedVersion)];

        var played = ReplayedRun.Of(
            replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host), playing);
        played.PlayToTheEnd();

        Assert.Multiple(() =>
        {
            Assert.That(played.FirstDifference, Is.Null, "the first checkpoint that differs");
            Assert.That(played.CheckpointsCompared, Is.EqualTo(replay.Checkpoints.Count), "compared");
        });
    }

    private static Replay TheReplayOfAnotherEngineVersion()
    {
        var bytes = RecordedRuns.BytesOf(Ticks);
        Replays.SetSimulationVersion(bytes, AnotherEngineVersion);
        return Replays.ReadFrom(bytes);
    }

    private static string Text(int version) => version.ToString(CultureInfo.InvariantCulture);

    // The module the replay names, at another version. Nothing registers: the refusal comes first.
    private sealed class ATradeModuleAtAnotherVersion : IModule
    {
        public NamespacedId Id => RecordedRuns.TradeId;

        public ModuleVersion Version => AnotherModuleVersion;

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder) =>
            throw new NotSupportedException("A refused replay builds no world.");
    }
}
